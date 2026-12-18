using AlbumSelector.Core;
using AlbumSelector.Services;
using Microsoft.Data.Sqlite;
using Xunit;

namespace AlbumSelector.Tests;

public class PhotoLabelTests
{
    [Fact]
    public async Task LegacyAndNewLabelsUseTitleCaseAndDeduplicateTagsInDatabase()
    {
        using var folder = new TestFolder(); var photo = folder.Image(); string path = folder.File("labels.albumproject");
        await using (var store = new ProjectStore(path))
        {
            await store.InitialiseAsync(); await store.AddSourceAsync(new(photo.SourceId, "Test", folder.Path)); await store.UpsertPhotosAsync([photo]);
            photo.Category = "  FAMILY PHOTOS  "; photo.Tags = "family, FAMILY; candid portrait";
            Assert.Equal("Family Photos", photo.Category);
            await store.SaveReviewAsync([photo]);
            var saved = Assert.Single(await store.ReadPhotosAsync()); Assert.Equal("Family, Candid Portrait", saved.Tags);
        }
        using (var db = new SqliteConnection($"Data Source={path};Pooling=False"))
        {
            db.Open(); using var cmd = db.CreateCommand();
            cmd.CommandText = "UPDATE photos SET category='fAMILY pHOTOS', tags='FAMILY, family; CANDID PORTRAIT'"; cmd.ExecuteNonQuery();
        }
        await using (var store = new ProjectStore(path))
        {
            await store.InitialiseAsync(); var saved = Assert.Single(await store.ReadPhotosAsync());
            Assert.Equal("Family Photos", saved.Category); Assert.Equal("Family, Candid Portrait", saved.Tags);
            Assert.True(PhotoTags.Contains(saved, "FAMILY")); Assert.True(PhotoTags.Contains(saved, "candid portrait"));
        }
        using var verify = new SqliteConnection($"Data Source={path};Pooling=False"); verify.Open(); using var query = verify.CreateCommand();
        query.CommandText = "SELECT category || '|' || tags FROM photos";
        Assert.Equal("Family Photos|Family, Candid Portrait", query.ExecuteScalar());
    }
}
