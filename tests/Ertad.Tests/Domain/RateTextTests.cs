using Ertad.Domain;

namespace Ertad.Tests.Domain;

/// <summary>P-12: the bid form shows the rate and the minimum commission per household order.</summary>
public class RateTextTests
{
    [Fact]
    public void The_rate_names_the_minimum_when_there_is_one()
    {
        Assert.Equal("Your commission here is 5 %, at least 0.15 ₾ per household order. It is fixed at your first bid and stays when you lower it.", Texts.RateText(5m, 0.15m));
        Assert.Equal("Your commission here is 4.5 %. It is fixed at your first bid and stays when you lower it.", Texts.RateText(4.5m, 0m));
    }
}
