using SkiaSharp;
using UglyToad.PdfPig;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Infrastructure.External;
public static class RegistrationFileValidation
{
    public const int MaximumPages = 200;
    public const long MaximumPixels = 20_000_000;
    public static void Validate(byte[] bytes, string contentType)
    {
        try
        {
            if (contentType == "application/pdf")
            {
                using var document = PdfDocument.Open(bytes, new ParsingOptions { UseLenientParsing = false });
                Rules.Require(document.NumberOfPages is> 0 and <= MaximumPages, 400, "DOCUMENT_PAGE_LIMIT");
                // Resolve pages and their content, rather than accepting a recognizable PDF header.
                foreach (var page in document.GetPages())
                    _ = page.Letters.Count;
            }
            else
            {
                using var data = SKData.CreateCopy(bytes);
                using var codec = SKCodec.Create(data);
                Rules.Require(codec is not null && codec.Info.Width > 0 && codec.Info.Height > 0 && (long)codec.Info.Width * codec.Info.Height <= MaximumPixels, 400, "DOCUMENT_IMAGE_DIMENSIONS_INVALID");
                using var bitmap = new SKBitmap(new SKImageInfo(codec!.Info.Width, codec.Info.Height, SKColorType.Rgba8888));
                Rules.Require(codec.GetPixels(bitmap.Info, bitmap.GetPixels()) == SKCodecResult.Success, 400, "DOCUMENT_CONTENT_INVALID");
            }
        }
        catch (BusinessException)
        {
            throw;
        }
        catch (Exception error)when (error is not OutOfMemoryException and not OperationCanceledException)
        {
            throw new BusinessException(400, "DOCUMENT_CONTENT_INVALID");
        }
    }
}
