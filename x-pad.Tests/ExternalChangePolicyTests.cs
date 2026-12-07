using x_pad.Services;

namespace x_pad.Tests;

public class ExternalChangePolicyTests
{
    [Theory]
    [InlineData(true, false, false, ExternalChangeAction.Reload)]
    [InlineData(true, true, false, ExternalChangeAction.Prompt)]
    [InlineData(false, false, false, ExternalChangeAction.Prompt)]
    [InlineData(false, true, false, ExternalChangeAction.Prompt)]
    [InlineData(true, false, true, ExternalChangeAction.IgnoreIdentical)]
    [InlineData(true, true, true, ExternalChangeAction.IgnoreIdentical)]
    [InlineData(false, false, true, ExternalChangeAction.IgnoreIdentical)]
    public void Decide_matches_expected(
        bool autoReload,
        bool dirty,
        bool identical,
        ExternalChangeAction expected)
    {
        var action = ExternalChangePolicy.Decide(autoReload, dirty, identical);
        Assert.Equal(expected, action);
    }
}
