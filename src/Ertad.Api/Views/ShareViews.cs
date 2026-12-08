using System.Security;
using Ertad.Data;
using Ertad.Domain;
using Microsoft.EntityFrameworkCore;
using C = Ertad.Contract;

namespace Ertad.Views;

/// <summary>The share page and its 1200 × 630 picture card (M-15, TECHNICAL 13.2). Made by the server from Ertad's own rows; nothing is fetched or sent.</summary>
public static class ShareViews
{
    public const string PreviewNote = "The preview shows once Ertad is on the internet. Until then, post the picture with the link.";

    public static async Task<C.SharePage> Page(View v, string code, string origin)
    {
        var facts = (await GroupViews.Load(v, v.Db.Groups.Where(g => g.Code == code))).SingleOrDefault() ?? throw DomainException.NotFound();
        var g = facts.Group;
        var few = PublicViews.Few(facts.Households, g.Rules ?? v.Rules);
        var ends = g.State is GroupState.Open or GroupState.Auction && v.Now < g.JoinUntil
            ? $"bidding ends {Texts.Time(g.JoinUntil)}"
            : facts.Card(v, false).StateText;
        var last = await v.Db.Groups.AsNoTracking().Where(x => x.ProductId == g.ProductId && x.AreaId == g.AreaId && x.Id != g.Id && x.Day < g.Day && x.Price != null)
            .OrderByDescending(x => x.EndsAt).Select(x => x.Price).FirstOrDefaultAsync();
        var lastText = string.Join(", ", new[] { last is { } p ? $"last time {Texts.Plain(p)}" : null, facts.Shop is { } s ? $"shop {Texts.Plain(s.Price)}" : null }.OfType<string>());
        var link = $"{origin}/s/{g.Code}";
        var counts = few ? "a few neighbours" : $"{Texts.Amount(facts.Quantity, g.Product.Unit)} · {facts.Households} households";
        var text = string.Join(" · ", new[] { $"{g.Product.Name}, {g.Area.Name}", counts, ends, lastText == "" ? null : lastText, link }.OfType<string>());
        return new C.SharePage(g.Code, Map.Product(v, g.Product), g.Area.Name, few ? null : facts.Households, few ? null : facts.Quantity, few, ends,
            lastText == "" ? null : lastText, text, link, $"/api/share/{g.Code}/card.svg", PreviewNote);
    }

    /// <summary>The picture card: product and place, the counts (or "a few neighbours"), the end and the last prices; system fonts, no image fetched.</summary>
    public static async Task<string> Card(View v, string code)
    {
        var page = await Page(v, code, "");
        static string E(string text) => SecurityElement.Escape(text); // XML specials only: "·" and Georgian stay as they are
        var counts = page.Few ? "a few neighbours" : $"{Texts.Amount(page.Quantity!.Value, page.Product.Unit)} · {page.Households} households";
        var lines = new List<string>
        {
            """<svg xmlns="http://www.w3.org/2000/svg" width="1200" height="630" viewBox="0 0 1200 630" font-family="system-ui, sans-serif">""",
            """<rect width="1200" height="630" fill="#4a1d44"/>""",
            """<rect x="48" y="48" width="1104" height="534" rx="28" fill="#f4f1f4"/>""",
            $"""<text x="96" y="170" font-size="72" font-weight="700" fill="#2b1729">{E(page.Product.Name)}</text>""",
            $"""<text x="96" y="236" font-size="40" fill="#6b5a69">{E(page.Place)}</text>""",
            $"""<text x="96" y="340" font-size="56" font-weight="600" fill="#2b1729">{E(counts)}</text>""",
            $"""<text x="96" y="410" font-size="36" fill="#6b5a69">{E(page.EndsText)}</text>""",
        };
        if (page.LastText is { } last)
            lines.Add($"""<text x="96" y="462" font-size="36" fill="#6b5a69">{E(last)}</text>""");
        lines.Add($"""<text x="96" y="540" font-size="30" font-weight="600" fill="#6f2a66">{E(v.Settings.IsDemo ? "Ertad · made-up demo data" : "Ertad · buy together with your neighbours")}</text>""");
        lines.Add("</svg>");
        return string.Join("\n", lines);
    }
}
