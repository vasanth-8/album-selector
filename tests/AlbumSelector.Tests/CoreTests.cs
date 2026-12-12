using AlbumSelector.Core;
using AlbumSelector.Services;
using Xunit;

namespace AlbumSelector.Tests;

public class CoreTests
{
    [Theory]
    [InlineData("IMG2.JPG", "IMG10.JPG")]
    [InlineData("IMG0002.JPG", "IMG10.JPG")]
    [InlineData("a9", "a100000000000000000000000000000")]
    public void NaturalFilenameOrder(string first, string second) => Assert.True(NaturalComparer.Instance.Compare(first, second) < 0);

    [Theory]
    [InlineData(CategoryMode.Hierarchy, "Reception/Family/Groom")]
    [InlineData(CategoryMode.FirstLevel, "Reception")]
    [InlineData(CategoryMode.FirstTwoLevels, "Reception/Family")]
    [InlineData(CategoryMode.Depth, "Reception/Family")]
    [InlineData(CategoryMode.Flat, "")]
    [InlineData(CategoryMode.Manual, "Custom Category")]
    [InlineData(CategoryMode.JoinedFolders, "Reception - Family - Groom")]
    [InlineData(CategoryMode.Rating, "4 stars")]
    [InlineData(CategoryMode.Source, "Wedding")]
    public void CategoryMapping(CategoryMode mode, string expected)
    {
        var photo = new Photo { RelativePath = "Reception/Family/Groom/IMG1.JPG", Category = "Custom Category", SourceName = "Wedding", Rating = 4 };
        Assert.Equal(expected, CategoryMapper.Map(photo, new(mode)));
    }

    [Theory]
    [InlineData("..", "Uncategorised")]
    [InlineData("CON.jpg", "_CON.jpg")]
    [InlineData("a:b?c", "a_b_c")]
    [InlineData("Family. ", "Family")]
    public void SanitisesDestinationSegments(string input, string expected) => Assert.Equal(expected, CategoryMapper.SafeSegment(input));

    [Theory]
    [InlineData("=HYPERLINK(1)")]
    [InlineData("  +SUM(1)")]
    [InlineData("@bad")]
    public void CsvPreventsFormulaInjection(string value) => Assert.StartsWith("\"'", ExportService.CsvCell(value));

    [Theory]
    [InlineData("https://drive.google.com/drive/folders/Abc_123?resourcekey=key-1", "Abc_123", true)]
    [InlineData("https://drive.google.com/file/d/Abc_123/view", "Abc_123", false)]
    [InlineData("https://drive.google.com/open?id=Abc_123", "Abc_123", false)]
    public void ParsesDriveUrls(string url, string id, bool folder)
    { var parsed = GoogleDriveService.ParseLink(url); Assert.Equal(id, parsed.Id); Assert.Equal(folder, parsed.IsFolder); }

    [Theory]
    [InlineData("https://evil.test/drive/folders/a")]
    [InlineData("http://drive.google.com/drive/folders/a")]
    [InlineData("https://drive.google.com/open?id=..%2Fx")]
    public void RejectsInvalidDriveUrls(string url) => Assert.Throws<FormatException>(() => GoogleDriveService.ParseLink(url));
}
