using AlbumSelector.Core;
using Xunit;

namespace AlbumSelector.Tests;

public sealed class FolderScopeTests
{
    [Theory]
    [InlineData("Wedding/Candid/a.jpg", true)]
    [InlineData("Wedding\\Candid\\a.jpg", true)]
    [InlineData("Wedding/Candid/Burst/a.jpg", true)]
    [InlineData("Wedding/Candid portraits/a.jpg", false)]
    [InlineData("Wedding/Candid /a.jpg", false)]
    [InlineData("Wedding/Traditional/a.jpg", false)]
    [InlineData("wedding/Candid/a.jpg", false)]
    public void FolderBoundariesAndCaseDoNotDependOnHostPathSeparators(string path, bool expected)
    {
        var photo = new Photo { SourceId = "one", RelativePath = path };
        Assert.Equal("a.jpg", photo.Name);
        Assert.Equal(expected, new PhotoFolderScope("one", "Wedding/Candid").Contains(photo));
        Assert.Equal(expected, new PhotoFolderScope("one", "Wedding\\Candid").Contains(photo));
        Assert.False(new PhotoFolderScope("two", "").Contains(photo));
        Assert.True(new PhotoFolderScope("one", "").Contains(photo));
    }
}
