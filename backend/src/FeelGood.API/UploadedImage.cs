using FeelGood.Application;

namespace FeelGood.API;

/// <summary>A picture sent as the request body.</summary>
public sealed record UploadedImage(string ContentType, byte[] Content)
{
    private const int MaxBytes = 2 * 1024 * 1024;
    private static readonly byte[] JpegSignature = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public static async Task<UploadedImage> Read(HttpRequest request, CancellationToken ct)
    {
        using var content = new MemoryStream();
        var buffer = new byte[81920];
        for (int read; (read = await request.Body.ReadAsync(buffer, ct)) > 0;)
        {
            if (content.Length + read > MaxBytes) throw new FileTooLargeException("Slika može imati najviše 2 MB.");
            content.Write(buffer, 0, read);
        }
        var bytes = content.ToArray();
        // Trust the file signature, not the declared content type.
        var type = bytes.AsSpan().StartsWith(JpegSignature) ? "image/jpeg"
            : bytes.AsSpan().StartsWith(PngSignature) ? "image/png" : null;
        return type is null ? throw new InvalidInputException("Odaberite sliku u JPG ili PNG formatu.") : new(type, bytes);
    }
}
