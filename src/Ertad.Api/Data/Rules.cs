namespace Ertad.Data;

/// <summary>The rules the admin can change (TECHNICAL.md 7, A-7). Stored as jsonb in settings.rules. A group copies them when its auction opens.</summary>
public sealed record Rules
{
    public int CloseDaysBefore { get; init; } = 6;
    public int CloseDaysBeforeHomeElectronics { get; init; } = 13;
    public int AuctionHours { get; init; } = 48;
    public int AntiSnipingMinutes { get; init; } = 5;
    public int AntiSnipingMaxMinutes { get; init; } = 60;
    public decimal MinStepPercent { get; init; } = 1;
    public int AnswerHours { get; init; } = 24;
    public int AcceptHours { get; init; } = 12;
    public int TakeoverHours { get; init; } = 6;
    public int TakeoverMax { get; init; } = 2;
    public int ConfirmWithoutCodeHours { get; init; } = 48;
    public int ReportHours { get; init; } = 48;
    public int SupplierAnswerHours { get; init; } = 24;
    public int DecideDays { get; init; } = 7;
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
    public bool CommissionOn { get; init; } = true;
    public bool PlansOn { get; init; } = true;
    public bool PlusOn { get; init; } = true;
    public decimal ProFee { get; init; } = 49.00m;
    public int FreeAuctions { get; init; } = 10;
    public int FreeAreas { get; init; } = 2;
    public decimal ProReduction { get; init; } = 1;
    public decimal PlusFee { get; init; } = 4.00m;
    public decimal PlusReturnPercent { get; init; } = 50;

    public static readonly Rules Default = new();
}
