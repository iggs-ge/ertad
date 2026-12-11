using Ertad.Config;
using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Microsoft.EntityFrameworkCore;
using Area = Ertad.Data.Area;
using Household = Ertad.Data.Household;

namespace Ertad.Flow;

/// <summary>Households and their people (P-22, M-10).</summary>
public static class HouseholdFlow
{
    public const int InvitationDays = 7, PasswordLinkHours = 24;
    private static readonly OrderState[] Active = [OrderState.Ordered, OrderState.ReadyForPickup, OrderState.HandedOver, OrderState.NobodyHome];
    private static readonly WishState[] NotOrdered = [WishState.Waiting, WishState.InGroup, WishState.Asked, WishState.Yes, WishState.No];

    // ---- People ----

    public static async Task<User> AddUser(Work work, string name, string email, string passwordHash, Role role)
    {
        email = email.Trim().ToLowerInvariant();
        if (await work.Db.Users.AnyAsync(u => u.Email == email))
            throw new DomainException(ErrorCode.EmailInUse, "There is already an account with this email. Please sign in.");
        var user = new User { Name = name.Trim(), Email = email, PasswordHash = passwordHash, Role = role };
        work.Db.Add(user);
        await work.Save();
        return user;
    }

    public static void Check(Validation v, NewHousehold input, bool areaExists, string path = "")
    {
        v.Check(areaExists, path + "areaId", "Choose your area.");
        v.Check(input.People is >= 1 and <= 8, path + "people", "Choose 1 to 8 people.");
        if (input.Kind == HouseholdKind.Business)
            BusinessFlow.Check(v, input.Company, path); // M-14
        else
            v.Check(input.Company is null, path + "company", "Only a business gives a company.");
    }

    public static async Task<Household> Create(Work work, User user, NewHousehold input, string path = "")
    {
        if (user.HouseholdId is not null)
            throw DomainException.NotNow("You already have a household.");
        var area = await work.Db.Areas.SingleOrDefaultAsync(a => a.Id == input.AreaId);
        Validation.Run(v => Check(v, input, area is not null, path));
        // A new household prefers the door without address or phone (askDelivery): the first tick, Join or pay asks in place (M-3.9, M-5.7, M-6.6).
        var household = new Household { Name = NameFor(user.Name), Area = area!, AreaId = area!.Id, People = input.People, HasBaby = input.HasBaby, HasPets = input.HasPets, Prefers = Way.Door,
            Kind = input.Kind };
        if (input.Kind == HouseholdKind.Business)
        {
            await BusinessFlow.Save(work, household, input.Company!);
            (household.Name, household.People, household.HasBaby, household.HasPets) = (household.CompanyName!, 1, false, false);
        }
        work.Db.Add(household);
        await work.Save();
        Enter(work, user, household);
        work.History("made the household", household: household.Id);
        await work.Save();
        return household;
    }

    private static string NameFor(string person)
    {
        var first = person.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
        return $"{(first.Length > 70 ? first[..70] : first)}'s home";
    }

    private static void Enter(Work work, User user, Household household)
    {
        (user.Household, user.HouseholdId, user.JoinedHouseholdAt) = (household, household.Id, work.Now);
        work.ForgetMembers(household.Id);
    }

    /// <summary>The first member, or the one with the longest time after that one left.</summary>
    public static User? Owner(IEnumerable<User> members) => members.OrderBy(m => m.JoinedHouseholdAt).ThenBy(m => m.Id).FirstOrDefault();

    // ---- Invitations ----

    public static async Task<(string Path, DateTimeOffset ExpiresAt)> Invite(Work work, Household household)
    {
        var token = Tokens.New();
        var expires = work.Now.AddDays(InvitationDays);
        work.Db.Add(new Invitation { HouseholdId = household.Id, InvitedBy = work.Actor.UserId!.Value, TokenHash = Tokens.Hash(token), ExpiresAt = expires });
        work.History("made an invitation link", household: household.Id);
        await work.Save();
        return ($"/join/{token}", expires);
    }

    public static async Task<Invitation> FindInvitation(AppDb db, string token, DateTimeOffset now)
    {
        var hash = Tokens.Hash(token);
        return await db.Invitations.Include(i => i.Household).Include(i => i.InvitedByUser)
            .SingleOrDefaultAsync(i => i.TokenHash == hash && i.UsedAt == null && i.ExpiresAt > now && i.Household.ClosedAt == null) ?? throw DomainException.LinkNotFound();
    }

    public static async Task AcceptInvitation(Work work, User user, string token)
    {
        var invitation = await FindInvitation(work.Db, token, work.Now);
        if (user.HouseholdId == invitation.HouseholdId)
            throw DomainException.NotNow("You are already a member of this household.");
        invitation.UsedAt = work.Now;
        if (user.HouseholdId is { } old)
            await Leave(work, user, await work.Household(old), invitation.Household);
        Enter(work, user, invitation.Household);
        work.History("joined the household", household: invitation.HouseholdId);
        await work.Save();
    }

    /// <summary>What is true when a person leaves: refused while they are the only member and goods are ordered.</summary>
    public static async Task<(string? Refused, List<string> Texts)> WhatLeavingDoes(AppDb db, Household household, int members, bool deletes, DateTimeOffset now)
    {
        if (members > 1)
            return (null, [$"\"{household.Name}\" goes on with the others."]);

        var days = await db.Orders.Where(o => o.HouseholdId == household.Id && Active.Contains(o.State)).Select(o => o.DeliveryDay!.Value).Distinct().OrderBy(d => d).ToListAsync();
        if (days.Count > 0)
            return ($"Goods are ordered for {Texts.List(days.Select(Texts.Day))}, and you are the only member. This is possible when they are delivered.", []);
        var texts = new List<string> { $"You are the last member, so \"{household.Name}\" is closed. Its wishes and subscriptions end." };
        var problems = await db.Problems.CountAsync(p => p.HouseholdId == household.Id && (p.State == ProblemState.Open || p.State == ProblemState.Disputed));
        if (problems > 0)
            texts.Add($"{Problems(problems)} not answered yet. A refund for it still goes to the card.");
        return (null, texts);
    }

    private static string Problems(int count) => count == 1 ? "1 problem is" : $"{count} problems are";

    private static async Task Leave(Work work, User user, Household household, Household? next)
    {
        var (refused, _) = await WhatLeavingDoes(work.Db, household, household.Members.Count, next is null, work.Now);
        if (refused is not null)
            throw new DomainException(ErrorCode.HouseholdHasOrders, refused);
        var last = household.Members.Count == 1;
        work.History("left the household", household: household.Id);
        await Remove(work, user, household);
        if (last)
            await Close(work, household, next);
    }

    private static async Task Remove(Work work, User user, Household household)
    {
        household.Members.Remove(user);
        (user.Household, user.HouseholdId, user.JoinedHouseholdAt) = (null, null, null);
        foreach (var invitation in await work.Db.Invitations.Where(i => i.InvitedBy == user.Id && i.HouseholdId == household.Id && i.UsedAt == null).ToListAsync())
            invitation.UsedAt = work.Now; // the link of somebody who is not a member any more
        work.ForgetMembers(household.Id);
        await work.Save();
    }

    public static async Task RemoveMember(Work work, Household household, int userId)
    {
        if (Owner(household.Members)?.Id != work.Actor.UserId)
            throw new DomainException(ErrorCode.OwnerOnly, "Only the first member of the household can remove others.");
        var user = household.Members.SingleOrDefault(m => m.Id == userId) ?? throw DomainException.NotFound();
        if (user.Id == work.Actor.UserId)
            throw DomainException.NotNow("You cannot remove yourself. You can delete your account, or open an invitation of another household.");
        work.History("removed a person", household: household.Id);
        await Remove(work, user, household);
    }

    private static async Task Close(Work work, Household household, Household? next)
    {
        household.ClosedAt = work.Now;
        foreach (var subscription in await SubscriptionFlow.OfHousehold(work, household.Id))
            await SubscriptionFlow.Cancel(work, subscription, "The household was closed.");
        await SubscriptionFlow.EndWishes(work, await Wishes(work, household, NotOrdered), WishEnd.Cancelled, "The household was closed.");
        work.History("The household is closed", household: household.Id);
        // Nobody belongs to it any more, so nobody could delete this later (M-10.5).
        (household.Name, household.Address, household.Phone) = ("A closed household", null, null);
        (household.Street, household.HouseNumber, household.Flat, household.BuildingKey, household.StreetKey) = (null, null, null, null, null);
        foreach (var order in await work.Db.Orders.Where(o => o.HouseholdId == household.Id).ToListAsync())
            (order.Address, order.Phone) = (null, null);
        await work.Save();
    }

    private static Task<List<Data.Wish>> Wishes(Work work, Household household, params WishState[] states) =>
        work.Db.Wishes.Include(w => w.Group).Include(w => w.Product).Include(w => w.Household).Include(w => w.Subscription)
            .Where(w => w.HouseholdId == household.Id && states.Contains(w.State)).OrderBy(w => w.Id).ToListAsync();

    /// <summary>Erases the person. Numbers of past orders stay, without a person (M-10.5).</summary>
    public static async Task DeleteAccount(Work work, User user)
    {
        if (user.HouseholdId is { } id)
            await Leave(work, user, await work.Household(id), null);
        (user.Name, user.Email, user.PasswordHash, user.DeletedAt) = ("", null, null, work.Now);
        user.SessionNumber++;
        await work.Db.Notifications.Where(n => n.UserId == user.Id).ExecuteDeleteAsync();
        await work.Db.PasswordLinks.Where(l => l.UserId == user.Id).ExecuteDeleteAsync();
        await work.Save();
    }

    // ---- Passwords ----

    public static async Task<(string Path, DateTimeOffset ExpiresAt)> PasswordLink(Work work, User user)
    {
        foreach (var old in await work.Db.PasswordLinks.Where(l => l.UserId == user.Id && l.UsedAt == null).ToListAsync())
            old.UsedAt = work.Now; // only the newest link works
        var token = Tokens.New();
        var expires = work.Now.AddHours(PasswordLinkHours);
        work.Db.Add(new PasswordLink { UserId = user.Id, TokenHash = Tokens.Hash(token), ExpiresAt = expires });
        work.History("made a password link", household: user.HouseholdId);
        await work.Save();
        return ($"/password/{token}", expires);
    }

    /// <summary>"Forgot password" (M-1): one open case per email, whether or not it has an account.</summary>
    public static async Task Forgot(Work work, string email)
    {
        if (await work.Db.PasswordRequests.AnyAsync(r => r.Email == email && r.DoneAt == null))
            return;
        work.Db.Add(new PasswordRequest { Email = email });
        await work.Save();
    }

    /// <summary>A: the admin gave the person a link.</summary>
    public static async Task PasswordRequestDone(Work work, int id)
    {
        var request = await work.Db.PasswordRequests.SingleOrDefaultAsync(r => r.Id == id && r.DoneAt == null) ?? throw DomainException.NotFound();
        request.DoneAt = work.Now;
        await work.Save();
    }

    public static async Task<PasswordLink> FindPasswordLink(AppDb db, string token, DateTimeOffset now)
    {
        var hash = Tokens.Hash(token);
        return await db.PasswordLinks.Include(l => l.User).SingleOrDefaultAsync(l => l.TokenHash == hash && l.UsedAt == null && l.ExpiresAt > now && l.User.DeletedAt == null)
            ?? throw DomainException.LinkNotFound();
    }

    public static async Task<User> SetPassword(Work work, string token, string passwordHash)
    {
        var link = await FindPasswordLink(work.Db, token, work.Now);
        link.UsedAt = work.Now;
        link.User.PasswordHash = passwordHash;
        link.User.SessionNumber++; // other browsers are signed out
        await work.Save();
        return link.User;
    }

    // ---- What the household says about itself ----

    public static async Task Change(Work work, Household household, HouseholdInput input)
    {
        Validation.Run(v =>
        {
            v.Text(input.Name, "name");
            v.Check(input.People is >= 1 and <= 8, "people", "Choose 1 to 8 people.");
            CheckAddress(v, input.Address);
            v.Phone(Validation.Trim(input.Phone));
            if (household.Kind == HouseholdKind.Business && input.Company is not null)
                BusinessFlow.Check(v, input.Company, "");
            v.Check(household.Kind == HouseholdKind.Business || input.Company is null, "company", "Only a business gives a company; the kind is fixed at sign-up.");
            if (input.Prefers == Way.Door)
            {
                v.Check(input.Address is not null || (household.Street is null && household.Address is not null), "address", "For door delivery we need your address.");
                v.Check(!string.IsNullOrWhiteSpace(input.Phone), "phone", "For door delivery we need a phone number.");
            }
        });
        if (household.Kind == HouseholdKind.Business && input.Company is not null)
            await BusinessFlow.Save(work, household, input.Company);
        await SetAddress(work, household, input.Address);
        await CheckCaptainWay(work, household, input.Prefers);
        (household.Name, household.People, household.HasBaby, household.HasPets) = (input.Name.Trim(), input.People, input.HasBaby, input.HasPets);
        (household.Phone, household.Prefers) = (Validation.Trim(input.Phone), input.Prefers);
        work.History("changed the household", household: household.Id);
        await work.Save();
    }

    /// <summary>P /household/delivery (M-3.9, M-5.7, M-6.6): the way it prefers and, for the door, address and phone, given or already stored. Null keeps the stored one.</summary>
    public static async Task SetDelivery(Work work, Household household, DeliveryChoice input)
    {
        Validation.Run(v =>
        {
            CheckAddress(v, input.Address);
            v.Phone(Validation.Trim(input.Phone));
        });
        var phone = Validation.Trim(input.Phone) ?? household.Phone;
        if (input.Prefers == Way.Door && ((input.Address is null && household.Address is null) || phone is null))
            throw DomainException.Invalid(phone is not null ? "address" : "phone", "Add your address and phone for door delivery");
        if (input.Address is not null)
            await SetAddress(work, household, input.Address);
        await CheckCaptainWay(work, household, input.Prefers);
        (household.Prefers, household.Phone) = (input.Prefers, phone);
        work.History("changed the delivery", household: household.Id);
        await work.Save();
    }

    /// <summary>"Collect from my captain" (M-13.2) only with a captain of the own building, never the household itself.</summary>
    private static async Task CheckCaptainWay(Work work, Household household, Way prefers)
    {
        if (prefers == Way.Captain && await CaptainFlow.For(work.Db, household) is null)
            throw DomainException.Invalid("prefers", household.Flat is null ? "Add your flat to collect from your building's captain." : "Your building has no captain now.");
    }

    // ---- Address (M-10.1): street, number and flat ----

    public static void CheckAddress(Validation v, AddressInput? address)
    {
        if (address is null)
            return;
        v.Text(address.Street, "address.street", Addresses.MaxStreet);
        v.Check(address.Street is null || Addresses.StreetKey(address.Street) != "", "address.street", "Enter the name of the street.");
        v.Text(address.Number, "address.number", Addresses.MaxNumber);
        v.OptionalText(address.Flat, "address.flat", Addresses.MaxFlat);
    }

    /// <summary>Street, number and flat → shown text and keys. Null clears the fields; an old free-text address without fields stays (M-10.1).
    /// A captain does not change its building while its role is active.</summary>
    public static async Task SetAddress(Work work, Household household, AddressInput? address)
    {
        var (street, number, flat) = address is null ? (null, null, null) : (address.Street.Trim(), address.Number.Trim(), Validation.Trim(address.Flat));
        var buildingKey = street is null ? null : Addresses.BuildingKey(household.AreaId, street, number!);
        if (buildingKey != household.BuildingKey && household.BuildingKey is not null
            && await work.Db.Captains.AnyAsync(c => c.HouseholdId == household.Id && c.EndedAt == null))
            throw DomainException.NotNow("You are your building's captain. Stop being captain before you change the street or number.");
        if (street is null && household.Street is null)
            return; // an old free-text address stays until fields are saved
        (household.Street, household.HouseNumber, household.Flat) = (street, number, flat);
        (household.BuildingKey, household.StreetKey) = (buildingKey, street is null ? null : Addresses.StreetKeyOf(household.AreaId, street));
        household.Address = street is null ? null : Addresses.Text(street, number!, flat);
        if (household.Prefers == Way.Captain && await CaptainFlow.For(work.Db, household) is null)
            household.Prefers = Way.Door; // another building: its captain is not this one's (M-13.2)
    }

    /// <summary>The keys hold the area: they follow a change of area.</summary>
    private static void AddressKeys(Household household) =>
        (household.BuildingKey, household.StreetKey) = household.Street is { } street
            ? (Addresses.BuildingKey(household.AreaId, street, household.HouseNumber!), Addresses.StreetKeyOf(household.AreaId, street))
            : (null, null);

    // ---- Area (M-10.4) ----

    public static async Task<string?> WhyAreaCannotChange(AppDb db, Household household)
    {
        var names = await db.Wishes.Where(w => w.HouseholdId == household.Id && (w.State == WishState.Asked || w.State == WishState.Yes || w.State == WishState.Ordered)).OrderBy(w => w.Id).Select(w => w.Product!.Name).ToListAsync();
        return names.Count == 0 ? null : $"You have prices to pay or orders on the way: {Texts.List(names.Distinct())}. You can change the area when they are delivered or ended.";
    }

    public static async Task ChangeArea(Work work, Household household, int areaId)
    {
        var area = await work.Db.Areas.SingleOrDefaultAsync(a => a.Id == areaId) ?? throw DomainException.NotFound();
        if (area.Id == household.AreaId)
            throw DomainException.NotNow($"You already live in {area.Name}.");
        if (await WhyAreaCannotChange(work.Db, household) is { } refused)
            throw new DomainException(ErrorCode.AnswersOpen, refused);
        work.History($"moved from {household.Area.Name} to {area.Name}", household: household.Id);
        (household.Area, household.AreaId) = (area, area.Id);
        AddressKeys(household);

        await LeaveGroups(work, household, WishEnd.MovedArea);
        var subscriptions = await SubscriptionFlow.OfHousehold(work, household.Id);
        foreach (var subscription in subscriptions)
            foreach (var day in subscription.Days.Where(d => d.Day >= work.Today).ToList())
            {
                subscription.Days.Remove(day);
                work.Db.Remove(day);
            }
        await work.Save();
        await PlaceAll(work, household);
        foreach (var subscription in subscriptions)
            await SubscriptionFlow.MakeWishes(work, subscription);
    }

    /// <summary>InGroup wishes: one-time ones wait, those of subscriptions end.</summary>
    private static async Task LeaveGroups(Work work, Household household, WishEnd reason)
    {
        var wishes = await Wishes(work, household, WishState.InGroup);
        foreach (var wish in wishes)
        {
            work.History($"leaves the group of {wish.Product!.Name}", group: wish.GroupId, household: household.Id);
            if (wish.SubscriptionId is not null)
                await WishFlow.End(work, wish, reason);
            else
                WishFlow.ToWaiting(wish);
        }
        await work.Save();
    }

    private static async Task PlaceAll(Work work, Household household)
    {
        foreach (var wish in (await Wishes(work, household, WishState.Waiting)).Where(w => w.ProductId is not null))
            await Placement.Place(work, wish);
    }

    // ---- Saved test card (M-10.2) ----

    public static async Task SaveCard(Work work, Household household, string cardRef)
    {
        household.CardRef = cardRef;
        household.CardFingerprint = await work.Payments.Test.FingerprintOf(cardRef); // records follow cards (decision 16), captain neighbours (M-13.4)
        household.CardSavedAt = work.Now;
        work.History("saved a test card", household: household.Id);
        await work.Save();
    }

    /// <summary>Removes the card. Automatic yes then asks, and Plus does not renew.</summary>
    public static async Task RemoveCard(Work work, Household household)
    {
        if (household.CardRef is not { } card)
            throw DomainException.NotNow("There is no saved test card.");
        await work.Payments.Test.RemoveMethod(card, work.Now);
        (household.CardRef, household.CardSavedAt) = (null, null);
        if (await PeriodFlow.ActiveOf(work.Db, PeriodKind.Plus, null, household.Id) is { } plus)
            plus.Renew = false;
        work.History("removed the saved test card", household: household.Id);
        await work.Save();
    }
}
