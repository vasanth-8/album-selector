namespace AlbumSelector.Core;

public sealed record ReviewSnapshot(Photo Photo, bool Selected, bool Favourite, bool Rejected, int Rating, string Category, string Tags, string Colour, long Order, bool BestShotOverride)
{
    public static ReviewSnapshot Capture(Photo p) => new(p, p.IsSelected, p.IsFavourite, p.IsRejected, p.Rating, p.Category, p.Tags, p.Colour, p.SelectionOrder, p.BestShotOverride);
    public void Apply() { Photo.IsSelected = Selected; Photo.IsFavourite = Favourite; Photo.IsRejected = Rejected; Photo.Rating = Rating; Photo.Category = Category; Photo.Tags = Tags; Photo.Colour = Colour; Photo.SelectionOrder = Order; Photo.BestShotOverride = BestShotOverride; }
}
