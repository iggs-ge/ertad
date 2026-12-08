namespace Ertad.Data;

/// <summary>The rules the admin can change (TECHNICAL.md 7, A-7). Stored as jsonb in settings.rules. A group copies them when its auction opens.</summary>
public sealed record Rules
{
    public int CloseDaysBefore { get; init; } = 6;
    /// <summary>Closing for categories with a long lead (Home and electronics).</summary>
    public int CloseDaysBeforeLongLead { get; init; } = 13;
    public int AuctionHours { get; init; } = 48;
    public int AntiSnipingMinutes { get; init; } = 5;
    public int AntiSnipingMaxMinutes { get; init; } = 60;
    public decimal MinStepPercent { get; init; } = 1;
    /// <summary>No price, also of a step, below this % of the ceiling (P-4).</summary>
    public decimal BidFloorPercent { get; init; } = 50;
    /// <summary>A hand bid this % or more below the lowest price (or the ceiling) asks one confirmation (P-4).</summary>
    public decimal ConfirmBelowPercent { get; init; } = 20;
    public int AnswerHours { get; init; } = 24;
    public int AcceptHours { get; init; } = 12;
    public int TakeoverHours { get; init; } = 6;
    public int TakeoverMax { get; init; } = 2;
    public int ConfirmWithoutCodeHours { get; init; } = 48;
    public int ReportHours { get; init; } = 48;
    public int SupplierAnswerHours { get; init; } = 24;
    /// <summary>The household answers an offered part within this time, else it is accepted (R-4).</summary>
    public int PartAnswerHours { get; init; } = 24;
    public int DecideDays { get; init; } = 3;
    /// <summary>Refunded disputes in recordDays from which a disputed claim is refunded half (R-6).</summary>
    public int ClaimHalfFrom { get; init; } = 2;
    /// <summary>... and from which it is refused (R-6).</summary>
    public int ClaimRefuseFrom { get; init; } = 3;
    /// <summary>A supplier that lost disputes to this many households in recordDays has its disputes refunded in full (R-6).</summary>
    public int SupplierLostHouseholds { get; init; } = 3;
    public int RateDays { get; init; } = 14;
    public int CancelAfterTakeoverHours { get; init; } = 12;
    public int CollectDays { get; init; } = 2;
    public int ShopPriceDays { get; init; } = 45;
    public int WishDays { get; init; } = 60;
    public int SuspendMissed { get; init; } = 2;
    public int SuspendLate { get; init; } = 3;
    public decimal SuspendRatingBelow { get; init; } = 3.0m;
    public int SuspendMinRatings { get; init; } = 5;
    public decimal WarnRatingBelow { get; init; } = 3.5m;
    public int RecordDays { get; init; } = 90;
    public int SuspendDays { get; init; } = 30;
    /// <summary>Below this many delivered supplier orders of freeWinFrom or more a supplier is new (P-4a).</summary>
    public int NewSupplierDeliveries { get; init; } = 3;
    public bool CommissionOn { get; init; } = true;
    public bool PlansOn { get; init; } = true;
    public bool PlusOn { get; init; } = true;
    public decimal ProFee { get; init; } = 49.00m;
    /// <summary>Counted wins a calendar month on Free without a fee (P-15).</summary>
    public int FreeWins { get; init; } = 5;
    /// <summary>Off the payout of each further counted win on Free (P-15).</summary>
    public decimal FreeExtraWinFee { get; init; } = 3.00m;
    /// <summary>A win counts towards <see cref="FreeWins"/> only from this value (price × quantity at the end), so small groups stay worth a bid (P-15).</summary>
    public decimal FreeWinFrom { get; init; } = 50;
    /// <summary>An auction opens only when the group is worth this at its ceiling; below it the group waits for more households (7.2).</summary>
    public decimal MinGroupValue { get; init; } = 30;
    /// <summary>The Plus returns of one period never exceed this many times its fee (P-18).</summary>
    public decimal PlusCapFees { get; init; } = 5;
    public int FreeAreas { get; init; } = 2;
    public decimal ProReduction { get; init; } = 1;
    public decimal PlusFee { get; init; } = 2.00m;
    /// <summary>% of the kept amount of an order (P-18).</summary>
    public decimal PlusReturnPercent { get; init; } = 1.5m;
    /// <summary>(a) of the ceiling is the shop price less this % (P-3).</summary>
    public decimal CeilingMarginPercent { get; init; } = 5;

    // ---- version 5 (TECHNICAL.md 7) ----
    /// <summary>Per order, 0 = off (P-12). Groups opened before version 5 have 0 in their copy.</summary>
    public decimal MinCommission { get; init; } = 0.15m;
    public decimal EarlyPayoutPercent { get; init; } = 80;
    public decimal EarlyFeePercent { get; init; } = 1.5m;
    public decimal EarlyFeeProPercent { get; init; } = 1.0m;
    /// <summary>Done supplier orders before early payout (P-22).</summary>
    public int EarlyMinDone { get; init; } = 5;
    /// <summary>A business may want up to this many times a product's most (M-14).</summary>
    public int BusinessMostTimes { get; init; } = 10;
    public decimal BusinessPlusFee { get; init; } = 10.00m;
    /// <summary>A new payer's holds per 30 days over all its homes (M-12).</summary>
    public decimal NewPayerLimit { get; init; } = 150.00m;
    /// <summary>Orders confirmed by code with no dispute after which a payer is not new.</summary>
    public int NewPayerConfirmed { get; init; } = 2;
    /// <summary>Card disputes decided for the payer in 90 days that stop its automatic yeses.</summary>
    public int PayerDisputesStop { get; init; } = 2;
    public int CaptainMinNeighbours { get; init; } = 4;
    public decimal CaptainMinOrders { get; init; } = 300.00m;
    public int HandOnHours { get; init; } = 48;
    public int ServiceMinHouseholds { get; init; } = 3;
    /// <summary>G-18: a public number needs this many different households behind it.</summary>
    public int PublicMinHouseholds { get; init; } = 3;
    /// <summary>A service's reference price is usable this many days.</summary>
    public int ReferenceDays { get; init; } = 180;
    public int ReceiptDays { get; init; } = 45;
    public int ReceiptMinHouseholds { get; init; } = 3;
    public decimal ReceiptOutlierPercent { get; init; } = 40;
    public decimal ReceiptBandPercent { get; init; } = 25;
    /// <summary>SU-1a: from this many supplier orders in the window the missed limit is a share.</summary>
    public int SuspendMissedFrom { get; init; } = 20;
    public decimal SuspendMissedPercent { get; init; } = 5;
    public int SuspendMinRatedOrders { get; init; } = 2;
    /// <summary>The test provider's fees: guesses (P-21).</summary>
    public decimal FeeTakePercent { get; init; } = 2.0m;
    public decimal FeeForeignPercent { get; init; } = 1.0m;
    public decimal FeeOperation { get; init; } = 0.05m;

    public static readonly Rules Default = new();
}
