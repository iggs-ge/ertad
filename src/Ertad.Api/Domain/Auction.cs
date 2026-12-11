using Ertad.Contract;
using Ertad.Data;

namespace Ertad.Domain;

/// <summary>The live reverse auction, P-1 to P-8. Pure.</summary>
public static class Auction
{
    public const int MaxSteps = 3;

    /// <summary>The present version of a bid. Seq orders ties (P-6).</summary>
    public sealed record Terms(int BidId, decimal Price, PriceStep[] Steps, decimal? Minimum, long Seq)
    {
        public decimal At(decimal q) => Money.PriceAt(Price, Steps, q);
    }

    public sealed record Refusal(ErrorCode Code, string Text);

    /// <summary>The lowest price at q, then the lowest seq (P-6).</summary>
    public static Terms? Leader(IEnumerable<Terms> active, decimal q) => active.OrderBy(t => t.At(q)).ThenBy(t => t.Seq).FirstOrDefault();

    /// <summary>Null, or the reason of S-3.3.</summary>
    /// <param name="autoQuantity">AutoQuantity at the highest price allowed now (BidForm.minimumMost), never at the bid's own price.</param>
    public static Refusal? WhyRefused(BidInput b, Terms? own, Terms? leader, decimal q, decimal ceiling, decimal stepPercent, decimal floorPercent, decimal autoQuantity, Unit u)
    {
        if (WrongSteps(b.Price, b.Steps) is { } wrong)
            return new Refusal(ErrorCode.Invalid, wrong);
        if (b.Price > ceiling || b.Steps.Any(s => s.Price > ceiling))
            return new Refusal(ErrorCode.AboveCeiling, $"Above the ceiling {Texts.Price(ceiling)}");
        var floor = Money.BidFloor(ceiling, floorPercent);
        if (Money.PriceAt(b.Price, b.Steps, q) < floor || b.Price < floor || b.Steps.Any(s => s.Price < floor))
            return new Refusal(ErrorCode.BelowFloor, $"Every price, also of a step, must be at least {Texts.Money(floor)} in this auction{(floorPercent == 50 ? " (half the ceiling)" : "")}.");
        if (leader is not null)
        {
            var lowest = leader.At(q);
            var most = lowest - Money.MinStep(lowest, stepPercent);
            var price = Money.PriceAt(b.Price, b.Steps, q);
            if (price > most)
                return new Refusal(ErrorCode.BidTooHigh, price == lowest && leader.BidId != own?.BidId
                    ? $"Someone bid {Texts.Price(lowest)} first. Your bid must be {Texts.Price(most)} or lower."
                    : $"Your price must be {Texts.Price(most)} or lower");
        }
        if (b.Minimum is { } minimum && minimum > autoQuantity)
            return new Refusal(ErrorCode.MinimumTooHigh, $"Your minimum can be at most {Texts.Amount(autoQuantity, u)}");
        return null;
    }

    /// <summary>P-1: at most 3 steps, larger steps with lower prices, all below the base price.</summary>
    public static string? WrongSteps(decimal basePrice, IReadOnlyList<PriceStep> steps)
    {
        if (steps.Count > MaxSteps)
            return $"Use at most {MaxSteps} lower prices for larger quantities.";
        var last = new PriceStep(0, basePrice);
        foreach (var step in steps.OrderBy(s => s.From))
        {
            if (step.From <= 0 || decimal.Round(step.From, 3) != step.From || step.Price <= 0 || decimal.Round(step.Price, 2) != step.Price)
                return "Each lower price needs a quantity above 0 with at most 3 decimals and a price above 0 with at most 2 decimals.";
            if (step.From == last.From || step.Price >= last.Price)
                return "A larger quantity needs a lower price, and every lower price must be below your price.";
            last = step;
        }
        return null;
    }

    /// <summary>P-1: when a bid is lowered, steps that are not below the new base price go.</summary>
    public static PriceStep[] KeptSteps(decimal newBase, IReadOnlyList<PriceStep> steps) => [.. steps.Where(s => s.Price < newBase)];

    /// <summary>P-8: what buys automatically at this price.</summary>
    public static decimal AutoQuantity(IEnumerable<(decimal Amount, decimal? Max, bool Auto)> wishes, decimal price) =>
        wishes.Where(w => w.Auto && w.Max >= price).Sum(w => w.Amount);
}
