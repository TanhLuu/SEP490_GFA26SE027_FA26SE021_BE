using BizConnect.B2BNetworking.Application.Features.Matching;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Matching;

/// <summary>The category rule shared with the AI Service; cases mirror its test_trade_pairs.py.</summary>
public sealed class ProductTitlesTests
{
    [Theory]
    [InlineData("Cần mua giấy kraft cuộn 150gsm", "Cuộn giấy Kraft nâu 150 g/m2", true)]
    [InlineData("Hạt nhựa PP nguyên sinh", "Thu mua hạt PP homo làm khay", true)] // "hạt … PP", one word apart
    [InlineData("Thuê dịch vụ kế toán thuế trọn gói", "Nhận làm kế toán thuế cho doanh nghiệp", true)]
    [InlineData("Cần mua gạo", "Gạo ST25 túi 5 kg", true)] // a one-word item inside the other title
    [InlineData("Cần mua giấy kraft cuộn 150gsm", "Giay kraft cuon", true)] // accents are ignored
    [InlineData("Cần mua giấy kraft cuộn 150gsm", "Giấy couche 150gsm", false)]
    [InlineData("Mua gạo tấm", "Gạo ST25 túi 5 kg", false)]
    [InlineData("Thuê dịch vụ kế toán thuế", "Dịch vụ thuê xe tải", false)] // "thuê" is filler, "thuế" is not
    [InlineData("Cần mua giấy kraft cuộn", "Kraft paper roll", false)]
    [InlineData("Cần mua gạo ST25 đóng túi 5 kg", "Gạo thơm ST25 Sóc Trăng", true)] // a shared product code
    [InlineData("Cần mua cáp điện CVV 3x2,5", "Dây CVV 3 lõi 2,5mm2", true)]
    [InlineData("Cần mua máy in Canon LBP2900", "Canon LBP2900 chính hãng", true)]
    [InlineData("Cần mua cáp CVV 3x2,5", "Cáp CXV 3x2,5", false)] // different codes
    [InlineData("Thuê sửa chữa máy lạnh văn phòng", "Sửa điều hòa tận nơi", true)] // synonyms written one way
    [InlineData("Cần thuê xe nâng điện 2 tấn", "Thuê forklift 2 tấn theo tháng", true)]
    [InlineData("Cần mua chuột máy tính không dây", "Chuột ko dây giá sỉ", true)]
    public void TitlesShareTheirItem(string first, string second, bool shared) =>
        Assert.Equal(shared, ProductTitles.ShareItem(first, second));

    [Theory]
    [InlineData("Thép thanh vằn D16 CB400", "d16 cb400")]
    [InlineData("cần mua gạo st25", "st25")]
    [InlineData("Hạt nhựa PP giao HCM xuất VAT", "pp")] // places and invoices are not codes
    [InlineData("Cáp CVV 2,5 mm2 cuộn 100 m", "cvv")]
    [InlineData("Giấy kraft 150gsm, 5kg, khổ 1m6", "")] // measures start with a digit
    [InlineData("CẦN MUA GIẤY KRAFT", "")] // an upper-case title is not a list of abbreviations
    public void ProductCodesOfATitle(string title, string codes) =>
        Assert.Equal(codes.Split(' ', StringSplitOptions.RemoveEmptyEntries).Order(), ProductTitles.Codes(title).Order());

    [Theory]
    [InlineData("Cần mua hạt nhựa PP nguyên sinh", "Hạt nhựa HDPE nguyên sinh", false)]
    [InlineData("Dây cáp điện CVV 3x2,5", "Cáp điện lực CXV 4x16", false)]
    [InlineData("Cần mua hạt nhựa PP nguyên sinh", "Thu mua hạt PP homo làm khay", true)]
    [InlineData("Thép thanh vằn D16 CB400", "Thép thanh vằn CB300 D16", true)] // one shared code is enough
    [InlineData("Cần mua hạt nhựa PP nguyên sinh", "Hạt nhựa nguyên sinh", true)] // no code on one side: not judged
    [InlineData("Hạt nhựa PP giao tận nơi HCM", "Hạt nhựa nguyên sinh xuất VAT", true)] // places and invoices are not grades
    [InlineData("Giấy kraft cuộn 150GSM", "Giấy kraft cuộn 80GSM", true)] // measures are compared as SPEC, not here
    [InlineData("Can mua hat nhua PP nguyen sinh", "Hạt nhựa HDPE", false)]
    [InlineData("cần mua gạo st25", "Gạo ST24 túi 5 kg", false)] // a code written in lower case
    [InlineData("Cáp CVV 2,5 mm2", "Cáp điện 2,5 mm2", true)] // a unit is not a code
    public void GradeCodesMustAgree(string first, string second, bool agree)
    {
        Assert.Equal(agree, ProductTitles.GradesAgree(first, second));
        Assert.Equal(agree, ProductTitles.GradesAgree(second, first));
    }

    [Theory]
    [InlineData("PACKAGING_PAPER", "PACKAGING", "Giấy kraft cuộn 150gsm", "PACKAGING_PAPER", "PACKAGING", true)]
    [InlineData("PACKAGING_PAPER", "PACKAGING", "Giấy kraft cuộn 150gsm", "PACKAGING_PRINTING", "PACKAGING", true)] // a neighbour naming the item
    [InlineData("PACKAGING_PAPER", "PACKAGING", "Thùng carton 5 lớp", "PACKAGING_CARTON", "PACKAGING", false)] // a neighbour, another item
    [InlineData("PACKAGING_PAPER", "PACKAGING", "Giấy kraft cuộn", "LOGISTICS_TRANSPORT", "LOGISTICS", false)] // another group
    [InlineData("PACKAGING_PAPER", "PACKAGING", "Giấy kraft cuộn", null, "PACKAGING", true)]
    [InlineData("PACKAGING_PAPER", "PACKAGING", "Giấy kraft cuộn", null, null, true)]
    [InlineData("PACKAGING_PAPER", null, "Giấy kraft cuộn", "PACKAGING_PRINTING", "PACKAGING", false)] // no known group to share
    public void CategoryAdmitsTheSameItemFromANeighbouringCategoryOnly(string leaf, string? group, string title,
        string? otherLeaf, string? otherGroup, bool admitted)
    {
        var subject = new MatchingSubject("NEED", Guid.NewGuid(), "Cần mua giấy kraft cuộn 150gsm", "", "BUY",
            CategoryCode: leaf, ParentCategoryCode: group);
        var post = new MatchingPost(Guid.NewGuid(), "SELL", title, "", CategoryCode: otherLeaf, ParentCategoryCode: otherGroup);

        Assert.Equal(admitted, ProductTitles.CategoryAdmits(subject, post));
    }

    [Theory]
    [InlineData("Cần mua chuột máy tính không dây", "Pin AA cho chuột không dây", true)]
    [InlineData("Cần mua gạo ST25 đóng túi 5 kg", "Bao PP dệt đựng gạo 25 kg", true)]
    [InlineData("Cần mua thép cuộn cán nóng", "Sơn chống gỉ cho thép", true)]
    [InlineData("Cần mua gạo tấm thơm", "Gạo tấm thơm cho bếp ăn công nghiệp", false)] // the part names the item
    [InlineData("Cần mua cục sạc điện thoại", "Sạc nhanh cho điện thoại Samsung", false)]
    [InlineData("Cần mua pin cho chuột không dây", "Pin AA cho chuột không dây", false)] // parts compared
    public void SomethingMadeForTheItemIsNotTheItem(string first, string second, bool accessory)
    {
        Assert.Equal(accessory, ProductTitles.AccessoryMismatch(first, second));
        Assert.Equal(accessory, ProductTitles.AccessoryMismatch(second, first));
    }
}
