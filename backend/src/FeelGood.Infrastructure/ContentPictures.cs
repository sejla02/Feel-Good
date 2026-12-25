namespace FeelGood.Infrastructure;

/// <summary>Illustrations for the content that comes with the platform.</summary>
internal static class ContentPictures
{
    public const string ContentType = "image/png";

    /// <param name="name">A file in the Images folder, without its extension.</param>
    public static byte[] Read(string name)
    {
        using var file = typeof(ContentPictures).Assembly.GetManifestResourceStream($"FeelGood.Infrastructure.Images.{name}.png")
            ?? throw new InvalidOperationException($"The picture {name} is missing.");
        using var content = new MemoryStream();
        file.CopyTo(content);
        return content.ToArray();
    }
}
