using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using PDFtoImage;
using SkiaSharp;

namespace BizConnect.Documents;

/// <summary>
/// Turns a document file returned by a "view" action into ONE page image stamped with who viewed it, so the
/// web viewer never receives the original file. <c>?page=N</c> (1-based) selects the page and <c>?width=</c>
/// the pixel width (600–2400); the response is <c>image/png</c> with <c>X-Page-Count</c>. Without
/// <c>page</c>: when <see cref="OriginalAllowed"/> the original passes through (the Business mobile app still
/// opens files), otherwise 400 <c>PAGE_REQUIRED</c>. PDF pages are rendered with PDFium; PNG, JPEG and WebP
/// are one page.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class ProtectedDocumentPagesAttribute : Attribute, IAsyncResultFilter
{
    public bool OriginalAllowed { get; init; }

    private const int MinWidth = 600, MaxWidth = 2400, DefaultWidth = 1400;

    public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        var request = context.HttpContext.Request;
        var hasPage = request.Query.TryGetValue("page", out var pageText);
        if (context.Result is not FileResult file)
        {
            await next();
            return;
        }
        if (!hasPage)
        {
            if (OriginalAllowed) await next();
            else context.HttpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
            if (!OriginalAllowed) await context.HttpContext.Response.WriteAsJsonAsync(new { code = "PAGE_REQUIRED" });
            return;
        }
        if (!int.TryParse(pageText, NumberStyles.None, CultureInfo.InvariantCulture, out var page) || page < 1)
        {
            context.HttpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.HttpContext.Response.WriteAsJsonAsync(new { code = "PAGE_INVALID" });
            return;
        }
        var width = int.TryParse(request.Query["width"], NumberStyles.None, CultureInfo.InvariantCulture, out var w)
            ? Math.Clamp(w, MinWidth, MaxWidth) : DefaultWidth;
        var bytes = await ReadAsync(file, context.HttpContext.RequestAborted);
        var stamp = Stamp(context.HttpContext, request.Query["label"]);

        int count;
        SKBitmap bitmap;
        if (file.ContentType.StartsWith("application/pdf", StringComparison.OrdinalIgnoreCase))
        {
#pragma warning disable CA1416 // PDFium ships for Windows, Linux and macOS, the platforms the services run on.
            count = Conversion.GetPageCount(bytes);
            if (page > count)
            {
                await NotFoundAsync(context.HttpContext);
                return;
            }
            bitmap = Conversion.ToImage(bytes, page: page - 1, options: new RenderOptions(Width: width, WithAspectRatio: true, WithAnnotations: true));
#pragma warning restore CA1416
        }
        else
        {
            count = 1;
            using var source = SKBitmap.Decode(bytes);
            if (source is null || page > 1)
            {
                await NotFoundAsync(context.HttpContext);
                return;
            }
            var height = (int)Math.Round(source.Height * (double)width / source.Width);
            bitmap = source.Resize(new SKImageInfo(width, Math.Max(1, height)), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear)) ?? source.Copy();
        }

        using (bitmap)
        {
            Watermark(bitmap, stamp);
            using var image = SKImage.FromBitmap(bitmap);
            using var png = image.Encode(SKEncodedImageFormat.Png, 90);
            var response = context.HttpContext.Response;
            response.Headers["X-Page-Count"] = count.ToString(CultureInfo.InvariantCulture);
            response.Headers["Access-Control-Expose-Headers"] = "X-Page-Count";
            response.Headers.CacheControl = "no-store";
            response.Headers["Content-Disposition"] = "inline";
            response.ContentType = "image/png";
            await response.Body.WriteAsync(png.ToArray(), context.HttpContext.RequestAborted);
        }
    }

    private static async Task<byte[]> ReadAsync(FileResult file, CancellationToken ct)
    {
        switch (file)
        {
            case FileContentResult content:
                return content.FileContents;
            case FileStreamResult stream:
                await using (stream.FileStream)
                {
                    using var buffer = new MemoryStream();
                    await stream.FileStream.CopyToAsync(buffer, ct);
                    return buffer.ToArray();
                }
            default:
                throw new InvalidOperationException("Protected document pages need an in-memory or stream file result.");
        }
    }

    private static Task NotFoundAsync(HttpContext http)
    {
        http.Response.StatusCode = StatusCodes.Status404NotFound;
        return http.Response.WriteAsJsonAsync(new { code = "PAGE_NOT_FOUND" });
    }

    /// <summary>Viewer label from the client (cleaned), the account from the token, the address and the time.</summary>
    private static string Stamp(HttpContext http, string? label)
    {
        var account = http.User.FindFirstValue("sub") ?? http.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
        var clean = new string((label ?? "").Where(c => !char.IsControl(c)).Take(80).ToArray()).Trim();
        var ip = http.Request.Headers["X-Forwarded-For"].FirstOrDefault()?.Split(',')[0].Trim()
            ?? http.Connection.RemoteIpAddress?.ToString() ?? "";
        var at = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, VietnamZone()).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
        var parts = new[] { clean, account.Length >= 8 ? "TK " + account[..8] : account, ip.Length > 0 ? "IP " + ip : "", at };
        return string.Join(" · ", parts.Where(p => p.Length > 0));
    }

    private static TimeZoneInfo VietnamZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time"); }
    }

    /// <summary>A dense diagonal stamp across the whole page, drawn into the pixels.</summary>
    private static void Watermark(SKBitmap bitmap, string text)
    {
        using var canvas = new SKCanvas(bitmap);
        var typeface = SKFontManager.Default.MatchCharacter('ệ') ?? SKTypeface.Default;
        var size = Math.Max(14f, Math.Min(bitmap.Width, bitmap.Height) / 34f);
        using var font = new SKFont(typeface, size);
        using var paint = new SKPaint { Color = new SKColor(30, 41, 59, 52), IsAntialias = true };
        canvas.Translate(bitmap.Width / 2f, bitmap.Height / 2f);
        canvas.RotateDegrees(-30);
        var gapX = font.MeasureText(text) + size * 3;
        var gapY = size * 4.2f;
        var span = (float)Math.Sqrt(bitmap.Width * (double)bitmap.Width + bitmap.Height * (double)bitmap.Height);
        var row = 0;
        for (var y = -span; y < span; y += gapY, row++)
            for (var x = -span + (row % 2 == 0 ? 0 : gapX / 2); x < span; x += gapX)
                canvas.DrawText(text, x, y, SKTextAlign.Left, font, paint);
    }
}
