using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Infrastructure.Business;
using SkiaSharp;
using Xunit;
namespace BizConnect.CompanyMembership.UnitTests;
public sealed class InputHardeningTests
{
    [Fact]
    public void AmountsCannotBeSavedThatWillLaterFailCheckout()
    {
        Assert.False(PromotionRules.Payable(1000.5m)); Assert.True(PromotionRules.Payable(1000));
        Assert.Throws<BusinessException>(() => PromotionRules.Terms(new() { DiscountType = Domain.Enums.PromotionDiscountType.AMOUNT,
            DiscountValue = 0.5m, AppliesToNewPurchase = true }, 2000));
    }
    [Fact]
    public void FileSignaturesAloneAreNotDocuments()
    {
        Assert.Throws<BusinessException>(() => RegistrationFileValidation.Validate("%PDF-1.7\nfake"u8.ToArray(), "application/pdf"));
        Assert.Throws<BusinessException>(() => RegistrationFileValidation.Validate([137,80,78,71,13,10,26,10], "image/png"));
        using var bitmap = new SKBitmap(1, 1);
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        RegistrationFileValidation.Validate(data.ToArray(), "image/png");
    }
}
