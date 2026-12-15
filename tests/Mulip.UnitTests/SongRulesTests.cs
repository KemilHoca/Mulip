using Mulip.Application.Library;
using Mulip.Core.Library;

namespace Mulip.UnitTests;

public sealed class SongRulesTests
{
    [Theory]
    [InlineData("3:45", 225, "3:45")]
    [InlineData(" 03:05 ", 185, "3:05")]
    [InlineData("0:01", 1, "0:01")]
    [InlineData("1:02:30", 3750, "1:02:30")]
    [InlineData("23:59:59", SongDuration.MaxSeconds, "23:59:59")]
    public void Valid_duration_is_parsed(string text, int seconds, string formatted)
    {
        Assert.True(SongDuration.TryParse(text, out var duration));
        Assert.Equal(seconds, duration.TotalSeconds);
        Assert.Equal(formatted, duration.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("abc")]
    [InlineData("225")]
    [InlineData("-3:45")]
    [InlineData("3:-5")]
    [InlineData("+3:45")]
    [InlineData("3:60")]
    [InlineData("60:00")]
    [InlineData("3:5")]
    [InlineData("3:4x")]
    [InlineData("0:00")]
    [InlineData("24:00:00")]
    [InlineData("1:2:3:4")]
    [InlineData("3.45")]
    [InlineData(":45")]
    public void Invalid_duration_is_rejected(string? text) => Assert.False(SongDuration.TryParse(text, out _));

    [Theory]
    [InlineData("sarki", "Şarkı")]
    [InlineData("cagri", "ÇAĞRI")]
    [InlineData("ISIK", "ışık")]
    [InlineData("istanbul", "İSTANBUL")]
    [InlineData("  ruzgar ", "Rüzgâr")]
    public void Search_ignores_case_and_turkish_marks(string typed, string stored) =>
        Assert.Equal(SearchText.Fold(stored), SearchText.Fold(typed));

    [Theory]
    [InlineData("", "", SongFieldError.TitleRequired, SongFieldError.DurationRequired)]
    [InlineData("   ", "3:00", SongFieldError.TitleRequired)]
    [InlineData("Ad", "üç dakika", SongFieldError.DurationInvalid)]
    [InlineData("Ad", "-1:00", SongFieldError.DurationInvalid)]
    public void Validator_reports_each_invalid_field(string title, string duration, params SongFieldError[] expected) =>
        Assert.Equal(expected, SongValidator.Validate(new SongDraft(title, "", duration), LibraryData.Empty));
}
