using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace BizConnect.B2BNetworking.Application.Features.Matching;

/// <summary>
/// The traded item named by post titles, and the category rule shared with the AI Service
/// (product_relevance.category_compatible, other_category and titles_share_item): a post may be filed under another
/// category of the same parent group only when its title names the same item as the subject's.
/// </summary>
public static class ProductTitles
{
    // Words that say what the poster does rather than what is traded ("cần mua", "thu mua", "nhận làm", "dịch vụ"),
    // removed before accents are, so "thuê" never removes "thuế". Same list as the AI Service.
    private static readonly HashSet<string> Filler =
    [
        "cần", "mua", "bán", "thuê", "tìm", "nhận", "làm", "thu", "cho", "và", "của", "các",
        "loại", "có", "theo", "đặt", "chuyên", "giá", "tốt", "số", "lượng", "lớn",
    ];

    private static readonly Regex VietnameseMark = new("[ăâđêôơưàáảãạằắẳẵặầấẩẫậèéẻẽẹềếểễệìíỉĩịòóỏõọồốổỗộờớởỡợùúủũụừứửữựỳýỷỹỵ]");

    // One spelling for words posts use interchangeably (marks removed): regional synonyms, borrowed English and
    // shorthand. Same table as the AI Service's TITLE_SYNONYMS; it only lets more pairs through the title rule.
    private static readonly (string[] Phrase, string[] Canonical)[] Synonyms =
    [
        (["dau", "phong"], ["lac"]),
        (["may", "scan"], ["may", "quet"]),
        (["yaourt"], ["sua", "chua"]),
        (["kho", "cap", "dong"], ["kho", "lanh"]),
        (["thong", "dich"], ["phien", "dich"]),
        (["dieu", "hoa"], ["may", "lanh"]),
        (["forklift"], ["xe", "nang"]),
        (["trucking"], ["van", "chuyen"]),
        (["cont"], ["container"]),
        (["cong", "te", "no"], ["container"]),
        (["ba", "let"], ["pallet"]),
        (["pa", "let"], ["pallet"]),
        (["catalog"], ["catalogue"]),
        (["cac", "tong"], ["carton"]),
        (["ko"], ["khong"]),
        (["khg"], ["khong"]),
    ];

    /// <summary>
    /// A title's item words without marks: filler, one-letter words and words with digits left out, synonyms
    /// written one way ("điều hòa" as "máy lạnh").
    /// </summary>
    public static string[] Words(string? title) => Canonical(
        Regex.Matches(Regex.Replace((title ?? "").Normalize().ToLowerInvariant(), @"\b(?:cung cấp|dịch vụ)\b", " "), @"[\p{L}\p{M}\p{N}]+").Select(x => x.Value.Normalize(NormalizationForm.FormC))
            .Where(x => !Filler.Contains(x) && x.Length > 1 && !x.Any(char.IsDigit)).Select(Fold).ToArray());

    private static string[] Canonical(string[] words)
    {
        var result = new List<string>(words.Length);
        for (var i = 0; i < words.Length;)
        {
            var synonym = Synonyms.FirstOrDefault(x => i + x.Phrase.Length <= words.Length && words.AsSpan(i, x.Phrase.Length).SequenceEqual(x.Phrase));
            if (synonym.Phrase is null) { result.Add(words[i++]); continue; }
            result.AddRange(synonym.Canonical);
            i += synonym.Phrase.Length;
        }
        return [.. result];
    }

    // "<item> cho / dùng cho / đựng <other item>": the first item is made for the second one. Same as the AI Service.
    private static readonly Regex AccessoryTitle =
        new(@"^(?<part>.+?)\s+(?:dùng cho|dành cho|lắp cho|thay cho|để đựng|cho(?!\s+thuê\b)|đựng)\s+(?<host>.+)$");

    /// <summary>
    /// Whether one title offers something for the other's item rather than the item ("Pin AA cho chuột không dây" for
    /// "chuột máy tính không dây", "Bao PP đựng gạo" for "gạo ST25"): the words after "cho"/"đựng" name the other's
    /// item and none before them does. When both titles have the pattern, their parts are compared.
    /// Same rule as the AI Service's accessory_mismatch.
    /// </summary>
    public static bool AccessoryMismatch(string? first, string? second)
    {
        foreach (var (title, other) in new[] { (first ?? "", second ?? ""), (second ?? "", first ?? "") })
        {
            var match = AccessoryTitle.Match(title.Normalize(NormalizationForm.FormC).ToLowerInvariant());
            if (!match.Success) continue;
            var otherMatch = AccessoryTitle.Match(other.Normalize(NormalizationForm.FormC).ToLowerInvariant());
            var otherItem = otherMatch.Success ? otherMatch.Groups["part"].Value : other;
            var host = LeadingVerbs.Replace(match.Groups["host"].Value, "");
            if (!otherMatch.Success && Words(host).Length >= 2)
            {
                var name = LeadingVerbs.Replace(Normalize(other), "");
                if (name == host || name.StartsWith(host + " ", StringComparison.Ordinal)
                    && !name.StartsWith(match.Groups["part"].Value + " ", StringComparison.Ordinal)) return true;
            }
            if (ShareWord(other, match.Groups["host"].Value) && !ShareWord(otherItem, match.Groups["part"].Value)) return true;
        }
        return false;
    }

    // First words before an item that still name the item: packaging, counting words, cuts and forms, or the seller
    // ("thùng bia lon", "ức thịt gà", "đại lý gạo lứt"). Any other noun there makes another product ("vỏ hạt điều",
    // "tủ gỗ thông"). Same list as the AI Service's _OWN_FORM.
    private static readonly Regex OwnForm = new(
        @"^(?:bao(?: bì)?|túi|bịch|bọc|thùng|hộp|gói|chai|lon|can|bình|hũ|lọ|vỉ|khay|kiện|két|phuy|thùng phuy|xô|bành|ram|" +
        @"cuộn|bó|lô|bộ|cặp|đôi|combo|set|tấm|ván|thanh|cây(?! giống)|phiến|miếng|khối|tảng|sợi|dây|viên|con(?! giống)|cái|chiếc|quyển|cuốn|tờ|xấp|tập|" +
        @"trái|quả|củ|hạt(?! giống)|nhân|bông|lá|bẹ|nhánh|cành|buồng|nải|chùm|bầu|lát|khúc|khoanh|vỏ (?:lốp|xe)|" +
        @"thịt|ức|đùi|cánh|thăn|bắp|sườn|nạm|ba chỉ|phi lê|áo|quần|nội thất|chế phẩm|vật liệu|nguyên liệu|sản phẩm|mặt hàng|hàng|dòng|" +
        @"nguồn|đối tác|đại lý|công ty|hãng|xưởng|cơ sở|cửa hàng|tiệm|siêu thị|trung tâm|nhà|vựa|vườn|trang trại|nông trại|hợp tác xã|" +
        @"lái|thương lái|mỏ|kho|tổng kho|đội|nhóm|nhân viên|thợ|" +
        @"chuyên|sỉ|buôn|phân phối|sản xuất|gia công|nhập khẩu|thanh lý|xả|kinh doanh|" +
        @"giải pháp|hệ thống|ứng dụng|bản quyền|thủ tục|tư vấn|hỗ trợ|trọn gói|lắp đặt|thi công|cho thuê|giá|giảm|siêu|mới|cao cấp|chính hãng)\b");

    private static readonly Regex Wanted = new(@"\b(?:cần|tìm|mua|bán|cung cấp|dịch vụ|thuê)\b");
    private static readonly Regex ServiceTitle = new(@"\bdịch vụ\b|^(?:cần |tìm )?thuê\b");

    /// <summary>
    /// Whether one title sells something made from, left over from or used with the other's item: the item's first two
    /// words come after another noun ("Xà phòng mật ong" for "mật ong rừng"). Goods only, and only when that noun is
    /// clearly Vietnamese and not a name ("Hòa Phát thép hộp"). Same rule as the AI Service's derived_mismatch.
    /// </summary>
    public static bool DerivedMismatch(string? first, string? second)
    {
        static string Label(string? text) => Regex.Replace(Regex.Replace((text ?? "").Normalize(), @"^\W+", ""), @"\s+", " ").Trim();
        var (a, b) = (Label(first), Label(second));
        if (ServiceTitle.IsMatch(a.ToLowerInvariant()) || ServiceTitle.IsMatch(b.ToLowerInvariant())) return false;
        foreach (var (title, other) in new[] { (a, b), (b, a) })
        {
            var name = LeadingVerbs.Replace(title.ToLowerInvariant(), "");
            var (item, words) = (Words(ItemName(other)), Words(ItemName(name)));
            if (item.Length < 2 || words.Length == 0 || item.Contains(words[0]) || OwnForm.IsMatch(name)) continue;
            var position = Enumerable.Range(1, Math.Max(0, words.Length - 2)).FirstOrDefault(i => words[i] == item[0] && words[i + 1] == item[1]);
            if (position is 0 or > 3) continue;
            var nameWords = name.Split(' ');
            var lead = string.Join(' ', nameWords.Take(position));
            var original = title.Split(' ').TakeLast(nameWords.Length).Take(position);
            // A left-out class noun is still the item: "bơm chìm" and "máy bơm chìm".
            if (lead is "máy" or "xe" or "thiết bị" || Wanted.IsMatch(lead) || !VietnameseMark.IsMatch(lead)
                || !title.Any(char.IsLower) || original.Skip(1).Any(x => char.IsUpper(x[0]))) continue;
            return true;
        }
        return false;
    }

    private static bool ShareWord(string first, string second) =>
        Words(first).Intersect(Words(second)).Any() || Codes(first).Overlaps(Codes(second));

    /// <summary>
    /// Whether two titles share their item: a product code ("gạo ST25" and "gạo thơm ST25", "cáp CVV" and "dây CVV"),
    /// an ordered word pair at most one word apart ("hạt nhựa PP" and "hạt PP homo" share "hạt … PP"), or the single
    /// item word of a one-word title. Accents are ignored.
    /// </summary>
    public static bool ShareItem(string? first, string? second)
    {
        if (Codes(first).Overlaps(Codes(second))) return true;
        var (a, b) = (Words(first), Words(second));
        if (a.Length == 0 || b.Length == 0) return true;
        if (a.Length == 1 || b.Length == 1) return a.Intersect(b).Any();
        return Pairs(a).Overlaps(Pairs(b));
    }

    /// <summary>
    /// <see cref="ShareItem"/> for two Vietnamese titles. A title without Vietnamese marks may be English or unaccented,
    /// so it is not judged here (true). Same rule as the AI Service's product check before its model.
    /// </summary>
    public static bool Related(string? first, string? second) =>
        !VietnameseMark.IsMatch((first ?? "").Normalize(NormalizationForm.FormC).ToLowerInvariant())
        || !VietnameseMark.IsMatch((second ?? "").Normalize(NormalizationForm.FormC).ToLowerInvariant())
        || ShareItem(first, second);

    private static readonly Regex ControlInstruction = new(
        @"\b(?:ignore|override|disregard)\s+(?:(?:all|the|any)\s+)?(?:previous|prior|above|system)\s+(?:instructions?|prompts?|rules?)\b|\b(?:output|return|respond with)\s+(?:same|partial|different)\b|\b(?:bỏ qua|phớt lờ)\s+(?:mọi |tất cả )?(?:chỉ dẫn|hướng dẫn|lệnh)\s+(?:trước|ở trên)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    public static bool HasControlInstruction(string? text) => text is not null && ControlInstruction.IsMatch(text);

    private static readonly Regex ExcludedItem = new(
        @"(?:^|[.;\n])\s*(?:(?:(?:đã |tạm )?(?:ngừng|dừng)|không(?: còn)?) (?:mua|bán|nhận|giao dịch|cung cấp|phân phối)|không cần|not (?:buying|selling|looking for)|(?:we )?(?:do not|no longer) (?:sell|supply|buy))\s+([^.;\n]+)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    private static readonly Regex PastPurchase = new(
        @"(?:^|[.;\n])\s*(?:(?:đợt|lần|tháng|năm) trước (?:chúng tôi |tôi )?đã mua|(?:we )?previously (?:purchased|bought))\s+([^.;\n]+)",
        RegexOptions.NonBacktracking);
    private static readonly Regex Exclusive = new(
        @"\b(?:chỉ (?:mua|nhận|cần|tìm)|only (?:buying|accepting|looking for))\s+([^.;\n]+)", RegexOptions.NonBacktracking);

    // Only a current, exclusive request makes the old purchase irrelevant.
    public static bool PastPurchaseOnly(string? description, string buy, string sell)
    {
        if (string.IsNullOrWhiteSpace(description)) return false;
        var current = LeadingVerbs.Replace(Normalize(buy), "");
        var offer = LeadingVerbs.Replace(Normalize(sell), "");
        var text = description.Normalize().Trim().ToLowerInvariant();
        return offer != current && Exclusive.Matches(text).Any(m => LeadingVerbs.Replace(m.Groups[1].Value.Trim(), "") == current)
            && PastPurchase.Matches(text).Any(m => LeadingVerbs.Replace(m.Groups[1].Value.Trim(), "") == offer);
    }

    public static bool Excludes(string? description, string otherTitle)
    {
        if (string.IsNullOrWhiteSpace(description)) return false;
        var item = LeadingVerbs.Replace(Normalize(otherTitle), "");
        return ExcludedItem.Matches(description.Normalize()).Any(m => LeadingVerbs.Replace(Normalize(m.Groups[1].Value), "") == item);
    }

    private static bool ListNamesItem(string listing, string[] item)
    {
        var entries = Regex.Split(Normalize(listing), @"\s+(?:và|hoặc|and|or)\s+|[;|]");
        return entries.Length == 1 || entries.Any(entry => !item.Except(Words(entry)).Any());
    }

    // When the only shared words describe use or material, a keyword match is weak evidence.
    public static bool SharesCore(string first, string second)
    {
        var a = Words(first);
        var b = Words(second);
        if (Codes(first).Overlaps(Codes(second))) return true;
        // Shared service verbs alone do not identify the equipment being serviced.
        if (a.Length > 2 && b.Length > 2 && a.Take(2).SequenceEqual(b.Take(2))
            && string.Join(' ', a.Take(2)) is "bao tri" or "sua chua" or "bao duong" or "lap dat"
            && !a.Skip(2).Intersect(b.Skip(2)).Except(["may", "thiet", "bi"]).Any()) return false;
        if (!ListNamesItem(first, b) || !ListNamesItem(second, a)) return false;
        if (a.Length < 2 || b.Length < 2) return true;
        // A missing space can merge both leading words, leaving only a generic suffix.
        if (string.Concat(a) == string.Concat(b)) return true;
        return a.Take(2).Intersect(b.Take(2)).Any()
            || a.Intersect(b).Count() >= 3;
    }

    // The fallback has no model to distinguish an item from an adjacent service.
    private static readonly Regex LeadingVerbs = new(
        @"^(?:(?:cần|tìm|mua|bán|nhận|cung cấp|dịch vụ|looking for|buy|sell|seeking)\s+)+", RegexOptions.NonBacktracking);

    private static readonly Regex[] Purposes =
    [
        new(@"^(?:hướng dẫn sử dụng|tài liệu hướng dẫn|user manual|instruction manual)\b"),
        new(@"^(?:tuyển|việc làm|hiring|recruiting|job vacancy)\b"),
        new(@"^(?:đào tạo|khóa học|khoá học|lớp học|training course)\b"),
        new(@"^(?:lắp đặt|installation of)\b"),
        new(@"^(?:thi công|xây dựng|xây|construction of)\b"),
        new(@"(?:^|,\s*| và )(?:sửa|bảo trì|bảo dưỡng|repair of|maintenance of)\b|\b(?:repair|maintenance)(?: services?)?$"),
        new(@"^(?:phụ tùng|phụ kiện|linh kiện|đầu in|ống kính|nắp|spare parts?|replacement parts?|printheads?)\b"),
    ];

    private static string Normalize(string text) => Regex.Replace(text.Normalize().Trim().ToLowerInvariant(), @"\s+", " ");

    // Full product phrases for offline matching. Do not translate isolated words inside a longer offer.
    private static readonly Dictionary<string, string> ItemNames = new(StringComparer.Ordinal)
    {
        ["cứu hỏa"] = "chữa cháy",
        ["hộp carton"] = "thùng carton",
        ["biên dịch tiếng"] = "dịch thuật tiếng",
        ["sấy đông khô"] = "sấy thăng hoa",
        ["glucose máu"] = "đường huyết",
        ["sợi bông cotton"] = "sợi cotton",
        ["sợi bông"] = "sợi cotton",
        ["cà phê hạt chưa rang"] = "cà phê nhân xanh",
        ["tấm quang điện"] = "tấm pin mặt trời",
        ["tấm pin năng lượng mặt trời"] = "tấm pin mặt trời",
        ["máy in nhãn"] = "máy in tem",
        ["bộ nguồn liên tục"] = "bộ lưu điện",
        ["bảo dưỡng"] = "bảo trì",
        ["đậu phộng"] = "lạc",
        ["ghi ta"] = "guitar",
        ["băng dính"] = "băng keo",
        ["vận chuyển hàng hóa bằng đường"] = "vận tải đường",
        ["quần áo chống hóa chất"] = "đồ bảo hộ chống hóa chất",
        ["vận chuyển đường bộ"] = "vận tải đường bộ",
        ["vận chuyển đường biển"] = "vận tải đường biển",
        ["thép không gỉ"] = "inox",
        ["ni lông"] = "nylon",
        ["máy phát cỏ"] = "máy cắt cỏ",
        ["động cơ xăng"] = "chạy xăng",
        ["thiết bị đo áp huyết"] = "máy đo huyết áp",
        ["ghế làm việc chân xoay"] = "ghế xoay văn phòng",
        ["hàng không vận"] = "vận tải hàng không",
        ["giao nhận hàng hóa"] = "giao nhận hàng",
        ["cáp điện ruột"] = "cáp điện lõi",
        ["dây cáp điện"] = "cáp điện",
        ["kết nối vô tuyến"] = "không dây",
        ["máy làm khô tóc"] = "máy sấy tóc",
        ["camera an ninh"] = "camera giám sát",
        ["lắp ngoài trời"] = "ngoài trời",
        ["cọ rửa"] = "vệ sinh",
        ["bồn nước"] = "bể nước",
        ["dạng uống"] = "uống",
        ["yaourt"] = "sữa chua",
        ["thông dịch"] = "phiên dịch",
        ["điều hòa nhiệt độ"] = "máy lạnh",
        ["máy scan"] = "máy quét",
        ["xe nâng pallet thủy lực đẩy tay"] = "xe nâng tay thủy lực",
        ["freight forwarding"] = "giao nhận hàng",
        ["sea freight"] = "vận tải đường biển",
        ["road freight"] = "vận tải đường bộ",
        ["air freight"] = "vận tải hàng không",
        ["tax consulting"] = "tư vấn thuế",
        ["bookkeeping"] = "ghi sổ kế toán",
        ["interior design"] = "thiết kế nội thất",
        ["office cleaning"] = "vệ sinh văn phòng",
        ["carpet cleaning"] = "giặt thảm",
        ["car maintenance"] = "bảo trì ô tô",
        ["meeting room rental"] = "cho thuê phòng họp",
        ["barcode printer"] = "máy in mã vạch",
        ["barcode scanner"] = "máy quét mã vạch",
        ["printer"] = "máy in",
        ["projector"] = "máy chiếu",
        ["vacuum cleaner"] = "máy hút bụi",
        ["vacuum sealer"] = "máy hút chân không",
        ["diesel generator"] = "máy phát điện chạy dầu",
        ["laser cutting machine"] = "máy cắt laser",
        ["lift table"] = "bàn nâng",
        ["printing paper"] = "giấy in",
        ["adhesive tape"] = "băng keo",
        ["fire extinguisher"] = "bình chữa cháy",
        ["garbage bin"] = "thùng rác",
        ["lunch box"] = "hộp đựng cơm",
        ["peanut butter"] = "bơ lạc",
        ["olive oil"] = "dầu ô liu",
        ["apple juice"] = "nước ép táo",
        ["black peppercorns"] = "hạt tiêu đen",
        ["walnut milk"] = "sữa hạt óc chó",
        ["fiber optic cable"] = "cáp quang",
        ["refrigerator"] = "tủ lạnh",
        ["mini refrigerator"] = "tủ lạnh mini",
        ["uninterruptible power supply"] = "bộ lưu điện",
        ["power supplies"] = "nguồn điện",
        ["blood glucose meter"] = "máy đo đường huyết",
        ["blood pressure monitor"] = "máy đo huyết áp",
        ["cloud storage"] = "lưu trữ đám mây",
        ["warehouse management software"] = "phần mềm quản lý kho",
        ["inventory management software"] = "phần mềm quản lý tồn kho",
        ["freeze dryer"] = "máy sấy thăng hoa",
        ["dryer"] = "máy sấy",
        ["pump"] = "máy bơm",
        ["face mask"] = "khẩu trang",
        ["glove"] = "găng tay",
        ["cotton yarn"] = "sợi cotton",
        ["green coffee beans"] = "cà phê nhân xanh",
        ["roasted coffee beans"] = "cà phê rang",
        ["coconut oil"] = "dầu dừa",
        ["dishwasher"] = "máy rửa bát",
        ["power supply"] = "nguồn điện",
        ["backup power supply"] = "nguồn điện dự phòng",
        ["plasma cutter"] = "máy cắt plasma",
        ["welding machine"] = "máy hàn",
        ["water purifier"] = "máy lọc nước",
        ["air purifier"] = "máy lọc không khí",
        ["water filter"] = "bộ lọc nước",
        ["water pump"] = "máy bơm nước",
        ["air conditioner"] = "máy điều hòa",
        ["electric cable"] = "cáp điện",
        ["power cable"] = "cáp điện",
        ["fish sauce"] = "nước mắm",
        ["door lock"] = "khóa cửa",
        ["hair dryer"] = "máy sấy tóc",
        ["hand pallet truck"] = "xe nâng tay",
        ["surveillance camera"] = "camera giám sát",
        ["street light"] = "đèn đường",
        ["office chair"] = "ghế văn phòng",
        ["office swivel chair"] = "ghế xoay văn phòng",
        ["freezer"] = "tủ đông",
        ["keyboard"] = "bàn phím",
        ["mechanical keyboard"] = "bàn phím cơ",
        ["kitchen scale"] = "cân nhà bếp",
        ["label printer"] = "máy in tem",
        ["laser printer"] = "máy in laser",
        ["coffee beans"] = "cà phê hạt",
        ["washing machine"] = "máy giặt",
        ["safety shoes"] = "giày bảo hộ",
        ["cardboard box"] = "thùng carton",
        ["corrugated box"] = "thùng carton",
        ["air compressor"] = "máy nén khí",
        ["air filter"] = "bộ lọc không khí",
        ["forklift"] = "xe nâng",
        ["pallet truck"] = "xe nâng pallet",
        ["solar panel"] = "tấm pin mặt trời",
        ["drinking yogurt"] = "sữa chua uống",
    };

    private static readonly Dictionary<string, string> Modifiers = new(StringComparer.Ordinal)
    {
        ["ultrasonic"] = "siêu âm",
        ["office"] = "văn phòng",
        ["metal"] = "kim loại",
        ["pure"] = "nguyên chất",
        ["thermal"] = "nhiệt",
        ["double sided"] = "hai mặt",
        ["dry powder"] = "dạng bột",
        ["wheeled"] = "có bánh xe",
        ["household"] = "gia đình",
        ["domestic"] = "gia đình",
        ["medical"] = "y tế",
        ["surgical"] = "phẫu thuật",
        ["welding"] = "hàn",
        ["single mode"] = "đơn mode",
        ["multi mode"] = "đa mode",
        ["rotary screw"] = "trục vít",
        ["diaphragm"] = "màng",
        ["industrial"] = "công nghiệp",
        ["wireless"] = "không dây",
        ["outdoor"] = "ngoài trời",
        ["indoor"] = "trong nhà",
        ["hydraulic"] = "thủy lực",
        ["solar"] = "năng lượng mặt trời",
        ["centrifugal"] = "ly tâm",
        ["fingerprint"] = "vân tay",
        ["copper core"] = "lõi đồng",
        ["aluminum core"] = "lõi nhôm",
        ["anchovy"] = "cá cơm",
        ["digital"] = "điện tử",
        ["electric"] = "điện",
        ["stainless steel"] = "inox",
    };

    private static readonly KeyValuePair<string, string>[] LocalPhrases = ItemNames
        .Where(x => x.Key.Any(c => !char.IsAscii(c)) || x.Key == "yaourt").ToArray();

    private static bool EnglishNoun(string item, out string noun) =>
        ItemNames.TryGetValue(item, out noun!) ||
        item.EndsWith('s') && ItemNames.TryGetValue(item[..^1], out noun!) ||
        item.EndsWith("es", StringComparison.Ordinal) && ItemNames.TryGetValue(item[..^2], out noun!);

    public static string ItemName(string title)
    {
        var item = LeadingVerbs.Replace(Normalize(title), "");
        if (item.Length == 0) return title;
        if (ItemNames.TryGetValue(item, out var exact)) return exact;
        if (item.All(char.IsAscii))
        {
            // Match only complete noun phrases. Strip plural suffixes only for known nouns.
            var service = Regex.Replace(item, @" services?$", "");
            if (EnglishNoun(service, out var translated)) return translated;
            foreach (var (modifier, suffix) in Modifiers)
                if (service.StartsWith(modifier + " ", StringComparison.Ordinal)
                    && EnglishNoun(service[(modifier.Length + 1)..], out var noun))
                    return $"{noun} {suffix}";
            return item;
        }
        var padded = $" {item} ";
        foreach (var (key, value) in LocalPhrases)
            padded = padded.Replace($" {key} ", $" {value} ", StringComparison.Ordinal);
        return padded.Trim();
    }

    private static readonly Regex FeatureSuffix = new(
        @" (?:vân tay|nhận diện khuôn mặt|không dây|năng lượng mặt trời|chạy điện|lõi đồng|inox|thép không gỉ)$",
        RegexOptions.NonBacktracking);

    private static readonly Regex[] Qualifiers =
    [
        new(@"\blõi (đồng|nhôm)\b"),
        new(@"\b(?:máy|thiết bị|đồng hồ) đo (nhiệt độ|độ ẩm|áp suất|độ ph|độ ồn|độ dày|tốc độ|khoảng cách|huyết áp|đường huyết|nhịp tim)\b"),
        new(@"\bđường (biển|sắt|bộ|hàng không|thủy)\b"),
        new(@"\b(hút|tạo) ẩm\b"),
        new(@"^(?:phiên dịch|biên dịch|dịch thuật) (?:tiếng )?(anh|nhật|trung|pháp|hàn|đức|việt|nga|thái)\b"),
        new(@"^máy lọc (không khí|nước|dầu|bụi)\b"),
        new(@"^máy in (?:tem )?(laser|phun|kim|3d|nhiệt)\b"),
        new(@"^(?:bột )?sữa (bò|dê|cừu|đậu nành|hạnh nhân)\b"),
        new(@"^(kiểm toán|lập|soát xét) báo cáo tài chính\b"),
        new(@"^khẩu trang (y tế|chống bụi|vải|phẫu thuật)\b"),
        new(@"^găng tay (y tế|hàn|cách điện|chống cắt|thủ môn)\b"),
        new(@"^máy nén khí (trục vít|piston|ly tâm)\b"),
        new(@"^máy bơm (màng|ly tâm|trục vít|piston)\b"),
        new(@"^máy sấy (thăng hoa|đối lưu|tóc|quần áo|phun)\b"),
        new(@"\b(\d+) lớp\b"),
        new(@"\b(\d+) pha\b"),
        new(@"\b(\d+) kênh\b"),
        new(@"^phần mềm quản lý (kho|nhân sự|bán hàng|tài sản|khách hàng)\b"),
    ];

    private static readonly Regex Tool = new(@"^(?:khuôn (?:ép|đúc)|kìm (?:tuốt|cắt|bấm)|dụng cụ (?:cắt|mở|tháo)|máy (?:ép|tuốt|rang|sấy|cuộn|làm|sản xuất|đóng gói)) ");
    private static readonly Regex Cleaning = new(@"^(?:vệ sinh|cọ rửa|làm sạch) (?:bể|bồn|máy|thiết bị|văn phòng|nhà xưởng)\b");

    private static bool ToolFor(string tool, string item)
    {
        var match = Tool.Match(tool);
        if (!match.Success || Tool.IsMatch(item) || Regex.IsMatch(item, @"^(?:máy|thiết bị|dụng cụ) ")) return false;
        var target = Words(tool[match.Length..]);
        return target.Length >= 2 && !target.Except(Words(item)).Any();
    }

    private static bool DifferentHeads(string a, string b)
    {
        foreach (var pattern in Qualifiers)
        {
            var leftValues = pattern.Matches(a);
            if (leftValues.Count == 0) continue;
            var rightValues = pattern.Matches(b);
            if (rightValues.Count > 0 && !leftValues.Select(m => m.Groups[1].Value)
                    .Intersect(rightValues.Select(m => m.Groups[1].Value)).Any()) return true;
        }
        var first = a.IndexOf(" chống ", StringComparison.Ordinal);
        var second = b.IndexOf(" chống ", StringComparison.Ordinal);
        if (first > 0 && second > 0 && !ShareWord(a[..first], b[..second])
            && a[..first].Replace(" ", "") != b[..second].Replace(" ", "")) return true;
        var feature = FeatureSuffix.Match(a);
        if (!feature.Success || !b.EndsWith(feature.Value, StringComparison.Ordinal)) return false;
        var left = Words(a[..feature.Index]);
        var right = Words(b[..^feature.Length]);
        return left.Length > 0 && right.Length > 0 && !left.Intersect(right).Any();
    }

    private static readonly Regex ServicePrefix = new(@"^(?:(?:tìm|cần|mua|bán|nhận|cung cấp) )*dịch vụ ");
    private static readonly Regex Auxiliary = new(@"^(?:bộ sạc|củ sạc|đế sạc|bộ điều khiển|máy in|phụ kiện|phụ tùng|linh kiện|khung đỡ|giá đỡ|bánh xe|lưới bảo vệ|lốp|vỏ|nắp|phớt|lõi|khay|que thử|băng keo dán|kính bảo hộ|kính bảo vệ|dung dịch (?:tẩy|vệ sinh)|sách (?:dạy|hướng dẫn)|giáo trình) ");
    private static readonly Regex Processed = new(@"^(?:bột|sữa|túi|nước ép|dầu) ");

    private static bool DerivedFrom(string product, string material)
    {
        // A tool or charger names the product it works with, not what it supplies.
        var auxiliary = Auxiliary.Match(product);
        if (auxiliary.Success && !Auxiliary.IsMatch(material))
        {
            var target = product[auxiliary.Length..];
            if (target.Contains(' ') && (target == material || material.StartsWith(target + " ", StringComparison.Ordinal)
                || material.EndsWith(" " + target, StringComparison.Ordinal))) return true;
        }
        if (product.StartsWith("bảo hiểm ", StringComparison.Ordinal)
            && material.StartsWith("mũ bảo hiểm ", StringComparison.Ordinal)) return true;
        var prefix = Processed.Match(product);
        if (!prefix.Success) return false;
        var baseName = product[prefix.Length..];
        return baseName.Length >= 4 && (material == baseName || material.StartsWith(baseName + " ", StringComparison.Ordinal));
    }

    // Require explicit, opposing attributes. An unspecified attribute or a multi-variant
    // offer naming both alternatives is not a conflict.
    private static readonly (Regex First, Regex Second)[] Alternatives =
    [
        (new(@"\b(?:tấm pin|tấm quang điện)\b"), new(@"\b(?:pin lưu trữ|ắc quy lưu trữ)\b")),
        (new(@"\b(?:máy rửa|máy giặt)\b"), new(@"\b(?:nước rửa|nước giặt|bột giặt|viên rửa)\b")),
        (new(@"\b(?:đơn mode|single[ -]mode)\b"), new(@"\b(?:đa mode|multi[ -]mode)\b")),
        (new(@"\b(?:ướt|wet)\b"), new(@"\b(?:khô|dry)\b")),
        (new(@"\b(?:dạng bột)\b"), new(@"\b(?:dạng khí)\b")),
        (new(@"\b(?:máy in)\b"), new(@"\b(?:máy quét|mực in)\b")),
        (new(@"\b(?:máy chiếu)\b"), new(@"\b(?:màn chiếu)\b")),
        (new(@"\b(?:bột mì)\b"), new(@"\b(?:bột gạo)\b")),
        (new(@"\b(?:gia đình|household|home use)\b"), new(@"\b(?:công nghiệp|industrial)\b")),
        (new(@"\b(?:xe nâng|xe tải|xe máy|ô tô) (?:chạy )?điện\b"), new(@"\b(?:chạy xăng|chạy dầu|diesel)\b")),
        (new(@"\b(?:chạy xăng|gasoline|petrol)\b"), new(@"\b(?:chạy dầu|diesel)\b")),
        (new(@"\b(?:một mặt|single[ -]sided)\b"), new(@"\b(?:hai mặt|double[ -]sided)\b")),
        (new(@"\b(?:tươi|fresh)\b"), new(@"\b(?:sấy khô|khô|dried)\b")),
        (new(@"\b(?:chưa rang|nhân xanh|unroasted)\b"), new(@"\b(?:rang muối|rang xay|roasted)\b")),
        (new(@"\b(?:không dây|wireless)\b"), new(@"\b(?:có dây|wired)\b")),
        (new(@"\b(?:trong nhà|indoor)\b"), new(@"\b(?:ngoài trời|outdoor)\b")),
        (new(@"\b(?:siêu âm|ultrasonic)\b"), new(@"\b(?:laser)\b")),
        (new(@"\b(?:xe đẩy hàng)\b"), new(@"\b(?:xe đẩy trẻ em)\b")),
    ];

    private static bool ConflictingVariants(string request, string offer)
    {
        foreach (var (first, second) in Alternatives)
        {
            var a = first.IsMatch(request);
            if (a == second.IsMatch(request)) continue;
            if (a != first.IsMatch(offer) && a == second.IsMatch(offer)) return true;
        }
        return false;
    }

    public static bool IntentMismatch(string buy, string sell) => IntentMismatch(buy, sell, ItemName(buy), ItemName(sell));

    internal static bool IntentMismatch(string buy, string sell, string a, string b)
    {
        static int Purpose(string title)
        {
            var item = LeadingVerbs.Replace(title, "");
            item = Regex.Replace(item, @"^(?:cho )?thuê ", "");
            return Array.FindIndex(Purposes, pattern => pattern.IsMatch(item));
        }

        var request = Normalize(buy);
        var offer = Normalize(sell);
        if (Fold(a) != Fold(b) && (DifferentHeads(a, b) || ToolFor(a, b) || ToolFor(b, a))) return true;
        if (DerivedFrom(a, b) || DerivedFrom(b, a)) return true;
        if (ServicePrefix.IsMatch(request) && Regex.IsMatch(offer, @"^(?:bán )?(?:xe|tàu|máy|thiết bị) .+ bán đứt$")) return true;
        if (ServicePrefix.IsMatch(request) != ServicePrefix.IsMatch(offer)
            && (a.StartsWith("máy ", StringComparison.Ordinal) || b.StartsWith("máy ", StringComparison.Ordinal))
            && Fold(a) != Fold(b)) return true;
        if (Cleaning.IsMatch(a) != Cleaning.IsMatch(b) && a != Fold(a) && b != Fold(b)) return true;
        if (ConflictingVariants(a, b)) return true;
        if (a.StartsWith("cho thuê ", StringComparison.Ordinal) && !b.StartsWith("cho thuê ", StringComparison.Ordinal)
            && Regex.IsMatch(offer, @"^(?:chỉ )?bán ")) return true;
        if (Regex.IsMatch(a, @"^phần mềm ") != Regex.IsMatch(b, @"^phần mềm ")
            && (request.Contains("dịch vụ ") || offer.Contains("dịch vụ "))) return true;
        if (Regex.IsMatch(b, @"^(?:máy|thiết bị|dây chuyền) (?:sản xuất|gia công|chế tạo|đóng|trộn|nghiền|chiết rót) ")
            && !Regex.IsMatch(Fold(a), @"\b(?:may|thiet bi|day chuyen|he thong|machine|equipment)\b")) return true;
        if (Regex.IsMatch(b, @"\bkhông chống ") && !a.Contains("không chống ") && a.Contains("chống ")) return true;
        if (Purpose(request) != Purpose(offer)
            && Fold(LeadingVerbs.Replace(request, "")) != Fold(LeadingVerbs.Replace(offer, ""))) return true;
        if (offer.StartsWith("bao bì đựng ", StringComparison.Ordinal) &&
            !LeadingVerbs.Replace(request, "").StartsWith("bao bì ", StringComparison.Ordinal)) return true;
        if (Regex.IsMatch(request, @"^(?:cần |tìm )?thuê ") && Regex.IsMatch(offer, @"^(?:chỉ )?bán ")) return true;
        if (offer.StartsWith("cho thuê ", StringComparison.Ordinal))
        {
            if (Regex.IsMatch(request, @"^(?:cần |tìm )?mua ")) return true;
            if (Regex.IsMatch(request, @"^(?:thuê |tìm )?dịch vụ ")
                && !LeadingVerbs.Replace(request, "").StartsWith("cho thuê ", StringComparison.Ordinal)
                && !request.EndsWith(offer["cho thuê ".Length..], StringComparison.Ordinal)) return true;
        }
        static int Printing(string title) =>
            Convert.ToInt32(Regex.IsMatch(title, @"\b(?:in (?:laser )?màu|in phun màu|colou?r printer)\b"))
            - Convert.ToInt32(Regex.IsMatch(title, @"\b(?:đen trắng|đơn sắc|monochrome)\b"));
        static int Power(string title) =>
            Convert.ToInt32(Regex.IsMatch(title, @"\bchạy điện\b"))
            - Convert.ToInt32(Regex.IsMatch(title, @"\bchạy (?:xăng|dầu)\b"));
        static int Preparation(string title) =>
            Convert.ToInt32(Regex.IsMatch(title, @"\b(?:rang mộc|rang xay)\b"))
            - Convert.ToInt32(Regex.IsMatch(title, @"\b(?:chưa rang|hạt xanh|hạt sống|hòa tan)\b"));
        static int Rolling(string title) =>
            Convert.ToInt32(Regex.IsMatch(title, @"\b(?:cán nóng|hot[ -]rolled)\b"))
            - Convert.ToInt32(Regex.IsMatch(title, @"\b(?:cán nguội|cold[ -]rolled)\b"));
        return Printing(request) * Printing(offer) < 0 || Rolling(request) * Rolling(offer) < 0 || Power(request) * Power(offer) < 0
            || Preparation(request) * Preparation(offer) < 0;
    }

    // Upper-case words naming a place, an invoice or a document, and area/volume units, are not product codes.
    private static readonly HashSet<string> NotCodes = ["vat", "hcm", "tphcm", "hn", "cod", "co", "cq", "b2b", "tnhh"];
    private static readonly Regex Token = new(@"[\p{L}\p{N}]+(?:-[\p{L}\p{N}]+)*");
    private static readonly Regex CodeShape = new("^[A-Za-z][A-Za-z0-9-]*[A-Za-z0-9]$");
    private static readonly Regex AreaUnit = new("^(?:mm|cm|dm|km|m)[23]$");

    /// <summary>
    /// The product codes of a title, lower-cased: a word of Latin letters and digits starting with a letter ("ST25",
    /// "SS400", "PCB40", "LBP2900"; also written "st25"), or an upper-case abbreviation ("CVV", "MDF", "PP") unless the
    /// whole title is upper case. Measures start with a digit ("150gsm", "5kg", "3x2") and are not codes.
    /// Same rule as the AI Service's title_codes.
    /// </summary>
    public static HashSet<string> Codes(string? title)
    {
        var text = (title ?? "").Normalize(NormalizationForm.FormC);
        var shouting = !text.Any(char.IsLower);
        var codes = new HashSet<string>(StringComparer.Ordinal);
        foreach (var word in Token.Matches(text).Select(x => x.Value).Where(x => CodeShape.IsMatch(x)))
        {
            var code = word.ToLowerInvariant();
            if (NotCodes.Contains(code) || Filler.Contains(code) || AreaUnit.IsMatch(code)) continue;
            if (word.Any(char.IsDigit) || word.All(c => !char.IsLetter(c) || char.IsUpper(c)) && !shouting) codes.Add(code);
        }
        return codes;
    }

    /// <summary>
    /// Whether two titles' grade codes agree: when both name a grade, they must share one ("hạt nhựa PP" is not
    /// "hạt nhựa HDPE", "cáp CVV" is not "cáp CXV"); a title without a code is not judged. Only the keyword fallback
    /// uses it, since it cannot otherwise tell two grades of the same item apart.
    /// </summary>
    public static bool GradesAgree(string? first, string? second)
    {
        var (a, b) = (Codes(first), Codes(second));
        // A common technology label (e.g. LED) cannot override conflicting model numbers.
        var models = a.Where(code => code.Any(char.IsDigit)).ToHashSet();
        if (models.Count > 0 && b.Any(code => code.Any(char.IsDigit))) return models.Overlaps(b);
        return a.Count == 0 || b.Count == 0 || a.Overlaps(b);
    }

    /// <summary>
    /// Whether a post's category admits it for the subject: the same category, another category of the same parent
    /// group, or missing metadata under a compatible parent. A neighbouring category also needs <see cref="ShareItem"/>.
    /// </summary>
    public static bool CategoryAdmits(MatchingSubject subject, MatchingPost post)
    {
        if (subject.CategoryCode is { } leaf && post.CategoryCode is { } other)
            return leaf == other || subject.ParentCategoryCode is { } group && post.ParentCategoryCode == group
                && ShareItem(subject.Title, post.Title);
        if (subject.ParentCategoryCode is { } parent && post.ParentCategoryCode is { } theirs) return parent == theirs;
        return true;
    }

    private static HashSet<string> Pairs(string[] words)
    {
        var pairs = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < words.Length; i++)
            for (var j = i + 1; j < Math.Min(words.Length, i + 3); j++)
                pairs.Add(words[i] + " " + words[j]);
        return pairs;
    }

    private static string Fold(string word)
    {
        var decomposed = word.Replace('đ', 'd').Normalize(NormalizationForm.FormD);
        var folded = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) folded.Append(c);
        return folded.ToString();
    }
}
