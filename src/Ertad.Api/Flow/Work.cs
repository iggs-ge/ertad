using Ertad.Data;
using Ertad.Domain;
using Ertad.Payments;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Flow;

/// <summary>One run of the writer: the database after the lock, the time, who acts, the rules, the payments, and what is told to whom.</summary>
public sealed class Work(AppDb db, DateTimeOffset now, Actor actor, Settings settings, IPaymentProvider provider, bool sendsEmail)
{
    /// <summary>Things of the same kind and day that happen within this time are one notification.</summary>
    private static readonly TimeSpan Together = TimeSpan.FromMinutes(5);

    private readonly Dictionary<int, List<int>> _members = [];

    public AppDb Db { get; } = Stamp(db, now);
    public DateTimeOffset Now => now;
    public DateOnly Today => Calendar.Day(now);
    /// <summary>Set again when a visitor becomes a member or supplier in this run.</summary>
    public Actor Actor { get; set; } = actor;
    /// <summary>The payer adding wishes or subscriptions for a household (14.5): they carry added_by_payer_id.</summary>
    public int? ActingPayer { get; set; }
    public Settings Settings => settings;
    /// <summary>The rules now. A group uses its own copy from the opening of its auction on.</summary>
    public Rules Rules => settings.Rules;
    private Payments.Payments? _payments;
    /// <summary>A failed refund, Plus return or payout is told by <see cref="OrderFlow.PaymentFailed"/>.</summary>
    public Payments.Payments Payments => _payments ??= new(Db, provider, p => OrderFlow.PaymentFailed(this, p));

    private static AppDb Stamp(AppDb db, DateTimeOffset now)
    {
        db.Now = now;
        return db;
    }

    /// <summary>Queries see only what is saved, so each step saves before the next one asks.</summary>
    public Task Save() => Db.SaveChangesAsync();

    public void History(string text, int? group = null, int? household = null, int? order = null, int? supplier = null) => Db.Add(new History
    {
        GroupId = group, HouseholdId = household, OrderId = order, SupplierId = supplier, ActorKind = Actor.Kind, ActorUserId = Actor.UserId, Text = text,
    });

    // ---- Notifications (TECHNICAL.md 11) ----

    /// <summary>Tells all members of a household. An unread row of the same kind and day of the last minutes gets the new line.</summary>
    /// <param name="many">The title when several things come together.</param>
    public async Task Member(int householdId, NotificationKind kind, DateOnly? day, string title, Func<int, string> many, string line, string link)
    {
        if (!_members.TryGetValue(householdId, out var members))
            _members[householdId] = members = await Db.Users.Where(u => u.HouseholdId == householdId && u.DeletedAt == null).Select(u => u.Id).ToListAsync();
        foreach (var user in members)
            await Add(user, householdId, kind, day, title, many, line, link, Together);
        if (!PayerKinds.Contains(kind))
            return;
        // 8.9: the household's Active payer gets its own line, with the household's name first and never a code, an address or a phone.
        if (!_payers.TryGetValue(householdId, out var payer))
            _payers[householdId] = payer = await Db.PayerLinks.Where(l => l.HouseholdId == householdId && l.State == PayerLinkState.Active)
                .Select(l => new PayerOf(l.Payer!.UserId, l.Household.Name, l.Payer.User.Name)).SingleOrDefaultAsync();
        if (payer is not null)
            await Add(payer.UserId, householdId, kind, day, $"{payer.Household} · {Texts.PayerTitle(kind, title, payer.Name)}", n => $"{payer.Household} · {Texts.PayerTitle(kind, many(n), payer.Name)}", Texts.ForPayer(kind, payer.Household, title, payer.Name),
                $"/payer/h/{householdId}/{(kind == NotificationKind.PayNeeded ? "pay" : "orders")}", Together);
    }

    private sealed record PayerOf(int UserId, string Household, string Name);
    private readonly Dictionary<int, PayerOf?> _payers = [];

    /// <summary>The member kinds a household's payer also gets (8.9).</summary>
    private static readonly HashSet<NotificationKind> PayerKinds = [NotificationKind.YesForYou, NotificationKind.PayNeeded, NotificationKind.Paid, NotificationKind.Ordered,
        NotificationKind.SupplierChanged, NotificationKind.NotOrdered, NotificationKind.Refunded, NotificationKind.CodeUsed, NotificationKind.NobodyHome, NotificationKind.NotCollected];

    /// <summary>Tells one person (a payer: payerAdded, payerEnded, payerInvited, payerMonth).</summary>
    public Task Person(int userId, NotificationKind kind, DateOnly? day, string title, string line, string link) =>
        Add(userId, null, kind, day, title, _ => title, line, link, Together);

    /// <summary>A payer link began or ended in this run: the next notices go to the right payer.</summary>
    public void ForgetPayer(int householdId) => _payers.Remove(householdId);

    /// <summary>Only for titles that name no single thing: several together keep this title.</summary>
    public Task Member(int householdId, NotificationKind kind, DateOnly? day, string title, string line, string link) =>
        Member(householdId, kind, day, title, _ => title, line, link);

    /// <summary>Tells a supplier in the app, and by email when email is set up and the demo is off; else the copy is kept as "not sent".</summary>
    /// <param name="sameDay">All of the same kind and day are one notification (auctions opened: one per day).</param>
    public async Task Supplier(int supplierId, NotificationKind kind, DateOnly? day, string title, Func<int, string> many, string line, string link, bool sameDay = false)
    {
        var (user, email) = await Db.Suppliers.Where(s => s.Id == supplierId).Select(s => new ValueTuple<int, string?>(s.UserId, s.User.Email)).SingleAsync();
        var row = await Add(user, null, kind, day, title, many, line, link, sameDay ? TimeSpan.FromDays(2) : Together);
        var sends = sendsEmail && email is not null;
        Db.Add(new Message
        {
            SupplierId = supplierId, ToEmail = email, Subject = $"Ertad: {title}", Body = $"{line}\n\n{LocalOnly.Address}{link}",
            State = sends ? MessageState.Waiting : MessageState.NotSent, NextTryAt = sends ? now : null,
        });
        _ = row;
    }

    /// <summary>Only for titles that name no single thing: several together keep this title.</summary>
    public Task Supplier(int supplierId, NotificationKind kind, DateOnly? day, string title, string line, string link, bool sameDay = false) =>
        Supplier(supplierId, kind, day, title, _ => title, line, link, sameDay);

    private async Task<Notification> Add(int user, int? householdId, NotificationKind kind, DateOnly? day, string title, Func<int, string> many, string line, string link, TimeSpan within)
    {
        var since = now - within;
        var row = Db.Notifications.Local.FirstOrDefault(n => n.UserId == user && n.Kind == kind && n.Day == day && n.ReadAt == null && n.UpdatedAt >= since)
            ?? await Db.Notifications.Where(n => n.UserId == user && n.Kind == kind && n.Day == day && n.ReadAt == null && n.UpdatedAt >= since)
                .OrderByDescending(n => n.Id).FirstOrDefaultAsync();
        if (row is null)
        {
            row = new Notification { UserId = user, HouseholdId = householdId, Kind = kind, Day = day, Title = title, Lines = [line], Link = link, UpdatedAt = now };
            Db.Add(row);
            return row;
        }
        if (!row.Lines.Contains(line))
        {
            row.Lines = [.. row.Lines, line];
            row.Title = many(row.Lines.Count);
            row.Link = row.Lines.Count > 1 && link.StartsWith("/supplier") ? row.Link : link;
        }
        row.UpdatedAt = now;
        return row;
    }

    public void ForgetMembers(int householdId) => _members.Remove(householdId);

    // ---- Loading, always after the lock ----

    public async Task<Group> Group(int id) =>
        await Db.Groups.Include(g => g.Product).Include(g => g.Area).Include(g => g.WinningBid).SingleOrDefaultAsync(g => g.Id == id) ?? throw DomainException.NotFound();

    /// <summary>The rules of a group: its copy from the opening on, the rules now before.</summary>
    public Rules RulesOf(Group group) => group.Rules ?? Rules;

    /// <summary>The wishes of a group in these states, in the order in which they joined.</summary>
    public Task<List<Wish>> Wishes(Group group, params WishState[] states) =>
        Db.Wishes.Include(w => w.Household).Include(w => w.Product).Include(w => w.Subscription)
            .Where(w => w.GroupId == group.Id && states.Contains(w.State)).OrderBy(w => w.JoinedGroupAt).ThenBy(w => w.Id).ToListAsync();

    /// <summary>Q: the amounts of the wishes InGroup that count (a business only while "sure", chapter 5).</summary>
    public Task<decimal> Quantity(Group group) => BusinessFlow.Quantity(Db, RulesOf(group), Now, group.Id);

    public async Task<Household> Household(int id) =>
        await Db.Households.Include(h => h.Area).Include(h => h.Members).SingleOrDefaultAsync(h => h.Id == id) ?? throw DomainException.NotFound();

    public async Task<Supplier> SupplierRow(int id) =>
        await Db.Suppliers.Include(s => s.PickupPoints).Include(s => s.User).SingleOrDefaultAsync(s => s.Id == id) ?? throw DomainException.NotFound();

    public Task<Subscription?> FindSubscription(int id) =>
        Db.Subscriptions.Include(s => s.Household.Area).Include(s => s.Days).Include(s => s.Items).ThenInclude(i => i.Product).SingleOrDefaultAsync(s => s.Id == id);

    private Dictionary<string, Category>? _categories;

    /// <summary>The category rows by key (the table is small; read once per writer run).</summary>
    public async Task<IReadOnlyDictionary<string, Category>> CategoryRows() =>
        _categories ??= await Db.Categories.AsNoTracking().ToDictionaryAsync(c => c.Key);

    /// <summary>A category row by key.</summary>
    public async Task<Category> CategoryOf(string key) => (await CategoryRows()).GetValueOrDefault(key) ?? throw DomainException.NotFound();

    /// <summary>M-14: what this household may want of the product (Product.MostFor with its kind).</summary>
    public async Task<decimal> MostFor(Product product, int householdId) =>
        product.MostFor(await Db.Households.Where(h => h.Id == householdId).Select(h => h.Kind).SingleAsync(), Rules);

    /// <summary>The keys of the categories table, to check a key from outside before it is stored.</summary>
    public async Task<IReadOnlySet<string>> CategoryKeys() => (await CategoryRows()).Keys.ToHashSet();

    public async Task<decimal> CategoryPercent(string category) =>
        await Db.Categories.Where(c => c.Key == category).Select(c => (decimal?)c.CommissionPercent).SingleOrDefaultAsync() ?? 0;
}
