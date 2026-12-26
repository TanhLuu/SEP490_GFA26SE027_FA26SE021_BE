"""What a Vietnamese sentence says differently from the one English sentence it was written from.

A small model gets most sentences right and turns some around: "a full refund" becomes "không được hoàn tiền", "361 cases" of
64 features "mỗi tính năng 361 ca", "Saturday" "thứ Sáu". The words that decide such a meaning are few and have few translations,
so they are looked up on both sides. Leaving something out is no fault; saying another thing is.
"""
import re

from app.core.vietnamese_policy import vietnamese_word
from app.features.assistant.question_reasoning import month_numbers
from app.features.execution.output_validation import evidence_numbers


def _any(*words):
    return re.compile(rf"\b(?:{'|'.join(words)})", re.I)


# What the Vietnamese sentence says: what the English one must have for it.
_SAID_ONLY_IF = tuple((re.compile(said, re.I), re.compile(written, re.I), meant) for said, written, meant in (
    # When, and in which case.
    (r'\btrước (?:khi|giờ|ngày|lúc|thời|hạn|\d)|\btrước(?=[.,;]|$)', r'\b(?:before|prior|ahead|advance|earlier|until|till|by|pre-?\w*|ago|no later|deadline|due|within|first|notice|between|previous\w*|from|to|not later)\b|[–-]', 'trước'),
    (r'(?<!trước )(?<!phía )\bsau (?:khi|giờ|ngày|lúc|thời|đó|\d)', r'\b(?:after\w*|follow\w*|later|then|next|since|from|upon|once|when|subsequent\w*|beyond|thereafter|past|and|post|if)\b', 'sau'),
    (r'\bmỗi ngày|\bhằng ngày|\bhàng ngày', r'\b(?:daily|day|days)\b', 'mỗi ngày'),
    (r'\bcuối tuần\b', r'\bweekend', 'cuối tuần'),
    # "24 weeks" are not "hai tháng".
    (r'\b(?:\d+|một|hai|ba|bốn|sáu|vài|mấy) tháng\b(?! (?:\d|một|hai|ba|tư|năm|sáu|bảy|tám|chín|mười))', r'\b(?:months?|quarter\w*|years?|annual\w*|semesters?|bi-?month\w*|monthly)\b', 'tháng'),
    (r'\b(?:\d+|một|hai|ba|bốn|sáu|vài|mấy) tuần\b', r'\b(?:(?:bi-?|two-?|mid-?)?week\w*|fortnight\w*|sprints?)\b', 'tuần'),
    (r'\b(?:\d+|một|hai|ba|bốn|sáu|vài|mấy) phút\b', r'\b(?:min|mins|minutes?)\b|\d ?(?:m|min)\b|\d:\d', 'phút'),
    (r'\bmãn tính\b', r'\b(?:chronic\w*|long-term|persistent)\b', 'mãn tính'),
    # Allowed, refused, done or not.
    (r'\b(?:chưa|vẫn còn|còn lại)\b.{0,25}\b(?:hoàn thành|hoàn tất|thực hiện|kiểm tra|kiểm thử|xử lý|giải quyết|xong|làm|đạt|chạy)\b|\bdang dở\b|\btồn đọng\b|\bđang chờ\b',
     r"\b(?:pending|not|never|yet|incomplete|unfinished|outstanding|open|wait\w*|await\w*|remain\w*|un\w+ed|without|n't|left|backlog|to be)\b|n't", 'chưa xong'),
    (r'\b(?:thất bại|không đạt|không thành công|bị trượt|bị rớt|không qua)\b', r"\b(?:fail\w*|unsuccess\w*|not|reject\w*|below|error\w*|miss\w*|never)\b|n't", 'không đạt'),
    (r'\b(?:đều|đã|được) (?:đạt|qua|thành công|vượt qua|đậu)\b', r'\b(?:pass\w*|succe\w*|achiev\w*|met|meet\w*|reach\w*|complet\w*|approv\w*|accept\w*|work\w*|ok|win|won|go through|went through|exceed\w*|over)\b', 'đạt'),
    (r'\b(?:bị )?(?:từ chối|bác bỏ)\b', r"\b(?:refus\w*|reject\w*|den(?:y|ied|ies)|declin\w*|turned? (?:down|away)|vot\w+ down|not|dismiss\w*|disallow\w*|void|bounce\w*)\b|n't", 'từ chối'),
    (r'\bmiễn phí\b|\bkhông (?:mất|tính|tốn|thu) (?:thêm )?(?:phí|tiền)\b', r"\b(?:free|no (?:\w+ )?(?:charge|fee|cost)|without (?:\w+ )?(?:charge|fee|cost)|waiv\w*|complimentary|included|not (?:\w+ )?(?:charge|pay|cost)\w*|nothing)\b|n't", 'miễn phí'),
    (r'\bphạt\b', r'\b(?:fin(?:e|ed|es)|penal\w*|charg\w*|punish\w*|sanction\w*|cost\w*|forfeit\w*|surcharge)\b', 'phạt'),
    (r'\b(?:thưởng|giải thưởng)\b', r'\b(?:bonus\w*|reward\w*|award\w*|prize\w*|incentiv\w*|won|win\w*)\b', 'thưởng'),
    (r'\bluôn(?: luôn)?\b', r'\b(?:always|every|all|any|continu\w*|constant\w*|permanent\w*|remain\w*|whenever|regardless|must|ever)\b', 'luôn'),
    # How much.
    (r'\bgấp (?:đôi|hai)\b', r'\b(?:doubl\w*|twice|two times|200 ?%)|\b2x\b|200%', 'gấp đôi'),
    (r'\bgấp ba\b', r'\b(?:tripl\w*|three times|thrice)|300%', 'gấp ba'),
    (r'\b(?:một|phân) nửa\b', r'\bhal(?:f|ves|v\w+)\b|50 ?%', 'một nửa'),
    (r'\btăng\b', r'\b(?:increas\w*|rais\w*|ris(?:e|es|ing)|rose|grow\w*|grew|add\w*|high\w*|more|up|gain\w*|boost\w*|improv\w*|exten\w*|scal\w*|strength\w*|expan\w*|surpass\w*|enhanc\w*|accelerat\w*|speed\w*|faster|surge\w*|climb\w*|plus|from .* to)\b', 'tăng'),
    (r'\bgiảm\b', r'\b(?:reduc\w*|decreas\w*|less|lower\w*|discount\w*|cut\w*|off|drop\w*|fewer|declin\w*|minim\w*|down|mitigat\w*|shr\w+|fall\w*|fell|sav\w+|reliev\w*|decay\w*|degrad\w*|shorten\w*|cheaper|loss|slow\w*|from .* to)\b', 'giảm'),
    (r'\b(?:đồng việt nam|vnđ|vnd|triệu đồng|nghìn đồng|ngàn đồng|\d đồng)\b', r'\b(?:vnd|vnđ|dong|đồng)\b|₫', 'đồng Việt Nam'),
    (r'\b(?:đô la|usd|đô-la)\b|\$', r'\b(?:usd|dollars?|us)\b|\$', 'USD'),
    (r'\b(?:eur|euro)\b|€', r'\b(?:eur|euros?)\b|€', 'EUR'),
    (r'\bbảng anh\b|\bgbp\b|£', r'\b(?:gbp|pounds?|sterling)\b|£', 'bảng Anh'),
    # Who and what: things the model likes to put in the place of another.
    (r'\b(?:bên|người|đơn vị) cho thuê\b', r'\b(?:own\w*|lessors?|landlords?|rentals?|lett?\w*|lease|provider|supplier)\b', 'bên cho thuê'),
    (r'(?<!cho )\b(?:bên|người) thuê\b', r'\b(?:hir\w*|lessees?|tenants?|rent\w*|leas\w*|customers?|occup\w*|employ\w*)\b', 'bên thuê'),
    (r'\bhội viên\b', r'\b(?:member\w*|dues|subscri\w*)\b', 'hội viên'),
    (r'\bhóa đơn\b', r'\b(?:invoic\w*|bills?|billing|receipts?|payment)\b', 'hóa đơn'),
    (r'\bnhà hàng\b', r'\b(?:restaurants?|dining|bistro|eater\w*)\b', 'nhà hàng'),
    (r'\bkhách sạn\b', r'\bhotels?\b', 'khách sạn'),
    (r'\bdanh thiếp\b', r'\b(?:business|name|visiting) cards?\b|\bvcard', 'danh thiếp'),
    (r'\bđiểm danh\b', r'\b(?:check(?:ed|ing|s)?[ -]?in|attend\w*|roll|sign(?:ed|ing)?[ -]in|register\w*|scan\w*)\b', 'điểm danh'),
    (r'\bsự kiện\b', r'\b(?:events?|incidents?|webhook|occurrences?|meetings?|happening)\b', 'sự kiện'),
    (r'(?<!mua/)\bbán\b(?! (?:kính|thời|đảo|cầu|dẫn|tự|kết|chuyên))', r'\b(?:sell\w*|sale\w*|sold|vend\w*|retail\w*|resale|resell\w*|trad\w*|auction\w*|purchas\w*|merchan\w*|commercial\w*)\b', 'bán'),
    (r'\bcho vay\b', r'\b(?:lend\w*|loan\w*|lent|borrow\w*|credit)\b', 'cho vay'),
    (r'\bsố điện thoại\b', r'\b(?:phones?|telephones?|tel|call|hotline|mobile|contact numbers?)\b', 'số điện thoại'),
    (r'\bliên hệ\b', r'\b(?:contact\w*|calls?|e-?mail\w*|reach\w*|writ\w*|phone\w*|ask\w*|tel|address\w*|speak|talk|desk|bookings?|enquir\w*|inquir\w*|touch|notify|report\w*)\b', 'liên hệ'),
    (r'\bmật khẩu\b', r'\bpass(?:word|code|phrase)s?\b', 'mật khẩu'),
    (r'\bgiao diện\b', r'\b(?:interfaces?|ui|screens?|pages?|front-?end|layout|view\w*|dashboard|design)\b', 'giao diện'),
    (r'\bđiều kiện\b', r'\b(?:condition\w*|terms?|requir\w*|if|eligib\w*|criteri\w*|provided|circumstanc\w*|qualif\w*|prerequisit\w*|subject to|only|must|rules?|constraint\w*|unless|assum\w*)\b', 'điều kiện'),
    (r'\bvượt (?:dự kiến|kế hoạch|chỉ tiêu|mức|quá)\b', r'\b(?:exceed\w*|over|above|beyond|surpass\w*|ahead|more|excess\w*|higher|greater|extra|longer|later)\b|>', 'vượt'),
    (r'\bkho[áa](?= (?!học|đào|tập|luyện|huấn|bồi|này|cuối|luận|tốt|\d))', r'\b(?:lock\w*|keys?|clos\w*|freez\w*|courses?|class\w*|block\w*|suspend\w*|disabl\w*|deactivat\w*)\b', 'khóa'),
    (r'\bnhân viên\b(?! vận hành)', r'\b(?:employ\w*|staff\w*|personnel|work\w*|crew|team\w*|technician\w*|officers?|clerks?|agents?|attendants?|workforce|hr|people|persons?|receptionist\w*|guards?|nurs\w*|headcount|salesperson|representativ\w*|duty|anyone|human)\b', 'nhân viên'),
    (r'\bthư ký\b', r'\b(?:secretar\w*|clerks?|registrar)\b', 'thư ký'),
    (r'\bthợ xây\b', r'\b(?:builders?|masons?|bricklayers?|construction workers?)\b', 'thợ xây'),
    (r'\bgiám đốc\b', r'\b(?:director\w*|executives?|ceo|cto|cfo|chief|heads?|managers?|president|principal|board)\b', 'giám đốc'),
    (r'\bbác sĩ\b', r'\b(?:doctors?|physicians?|surgeons?|dr|medical|clinicians?|vets?|veterinar\w*)\b', 'bác sĩ'),
    (r'\bgiáo viên\b', r'\b(?:teach\w*|instructors?|lecturers?|tutors?|trainers?|faculty)\b', 'giáo viên'),
    (r'\b(?:người dùng|người sử dụng)\b', r'\b(?:us(?:e|es|ed|er|ers|ing|age)|vus?|accounts?|visitors?|readers?|people|anyone|who|customers?|audience|personas?)\b', 'người dùng'),
    (r'\bphiên bản\b', r'\b(?:version\w*|editions?|releas\w*|v\d[\d.]*|upgrad\w*|variants?)\b|\d\.\d', 'phiên bản'),
    # Things and people with one name in each language.
    (r'\b(?:vận chuyển)\b', r'\b(?:transport\w*|ship\w*|deliver\w*|carr(?:y|ier|iers|ied|iage)|freight|haul\w*|mov(?:e|es|ed|ing)|logistic\w*|courier\w*|convey\w*|transit|cargo)\b', 'vận chuyển'),
    (r'\b(?:kỹ thuật viên)\b', r'\b(?:technic\w*|engineer\w*|mechanic\w*|operator\w*|fitters?)\b', 'kỹ thuật viên'),
    (r'\b(?:kỹ sư)\b', r'\b(?:engineer\w*)\b', 'kỹ sư'),
    (r'\b(?:thuốc giả|hàng giả)\b', r'\b(?:fake\w*|counterfeit\w*|false|forged)\b', 'giả'),
    (r'\b(?:đánh giá cao)\b', r'\b(?:valued?|appreciat\w*|highly|praise\w*|well regarded|esteem\w*)\b', 'đánh giá cao'),
    (r'\b(?:học viên)\b', r'\b(?:trainees?|students?|learners?|participants?|apprentic\w*|cadets?|course|training|pupils?)\b', 'học viên'),
    (r'\b(?:học sinh|sinh viên)\b', r'\b(?:students?|pupils?|undergraduates?|school\w*|graduates?)\b', 'học sinh'),
    (r'\b(?:hàng xóm|láng giềng)\b', r'\b(?:neighbou?r\w*)\b', 'hàng xóm'),
    (r'\b(?:cảnh sát|công an)\b', r'\b(?:police\w*|officers?|constab\w*)\b', 'cảnh sát'),
    (r'\b(?:tòa án)\b', r'\b(?:courts?|judg\w*|tribunal\w*|litigat\w*)\b', 'tòa án'),
    (r'\b(?:ngân hàng)\b', r'\b(?:bank\w*)\b', 'ngân hàng'),
    (r'\b(?:bệnh viện)\b', r'\b(?:hospital\w*|clinics?)\b', 'bệnh viện'),
    (r'\b(?:viêm phổi)\b', r'\b(?:pneumon\w*|lung\w*|pulmon\w*)\b', 'viêm phổi'),
    (r'\b(?:ung thư)\b', r'\b(?:cancer\w*|tumou?r\w*|oncolog\w*|carcino\w*|malignan\w*)\b', 'ung thư'),
    (r'\b(?:tiểu đường|đái tháo đường)\b', r'\b(?:diabet\w*)\b', 'tiểu đường'),
    (r'\b(?:huyết áp)\b', r'\b(?:blood pressure|hypertens\w*|hypotens\w*)\b', 'huyết áp'),
    (r'\b(?:mang thai|thai phụ|bà bầu)\b', r'\b(?:pregnan\w*|expect(?:ing|ant)|gestat\w*)\b', 'mang thai'),
    (r'\b(?:phụ nữ)\b', r'\b(?:women|woman|female\w*|matern\w*|pregnan\w*)\b', 'phụ nữ'),
    (r'\b(?:trẻ em|trẻ nhỏ|em bé)\b', r'\b(?:child\w*|kids?|minors?|infants?|bab(?:y|ies)|toddlers?|p(?:a)?ediatric\w*|under \d+|newborns?|junior\w*)\b', 'trẻ em'),
    (r'\b(?:người già|người cao tuổi)\b', r'\b(?:elder\w*|seniors?|older|aged|geriatric\w*|over \d+)\b', 'người cao tuổi'),
    (r'\b(?:ăn trộm|trộm cắp|mất trộm|đánh cắp)\b', r'\b(?:theft\w*|stolen|steal\w*|thie\w*|burgl\w*|robb\w*)\b', 'trộm'),
    (r'\b(?:hỏa hoạn|cháy nổ)\b', r'\b(?:fires?|burn\w*|explo\w*|blaze)\b', 'cháy'),
    (r'\b(?:lũ lụt|ngập lụt)\b', r'\b(?:flood\w*|inundat\w*)\b', 'lũ lụt'),
    (r'\b(?:máy bay|chuyến bay)\b', r'\b(?:aircraft|planes?|flights?|air\w*|fly\w*|aeroplanes?|helicopters?)\b', 'máy bay'),
    (r'\b(?:tàu hỏa|xe lửa)\b', r'\b(?:trains?|rail\w*)\b', 'tàu hỏa'),
    (r'\b(?:xe buýt)\b', r'\b(?:bus(?:es)?|coach\w*|shuttle\w*)\b', 'xe buýt'),
    (r'\b(?:đồ ăn|thức ăn|món ăn)\b', r'\b(?:foods?|meals?|dish\w*|cater\w*|snacks?|feed\w*|eat\w*|diet\w*|lunch\w*|dinner|breakfast)\b', 'thức ăn'),
    (r'\b(?:rượu|bia)\b', r'\b(?:alcohol\w*|wines?|beers?|spirits|liquor|drinks?|drunk\w*|bar)\b', 'rượu'),
    (r'\b(?:hút thuốc)\b', r'\b(?:smok\w*|tobacco|cigar\w*|vap\w*)\b', 'hút thuốc'),
    (r'\b(?:lương)\b', r'\b(?:salar\w*|wages?|pay|paid|payroll|payslip\w*|remunerat\w*|earn\w*|compensation|stipend)\b', 'lương'),
    (r'\b(?:nghỉ phép)\b', r'\b(?:leaves?|holidays?|vacation\w*|time off|day off|days off|absen\w*)\b', 'nghỉ phép'),
    (r'\b(?:thử việc)\b', r'\b(?:probation\w*|trial)\b', 'thử việc'),
    (r'\b(?:đình công)\b', r'\b(?:strik\w*|industrial action|walkout)\b', 'đình công'),
    (r'\b(?:quyên góp|từ thiện)\b', r'\b(?:donat\w*|charit\w*|philanthrop\w*|fundrais\w*|contribut\w*|non-?profit)\b', 'từ thiện'),
    (r'\b(?:cổ đông|cổ phần|cổ phiếu)\b', r'\b(?:share\w*|stock\w*|equit\w*)\b', 'cổ phần'),
    (r'\b(?:thừa kế)\b', r'\b(?:inherit\w*|heirs?|estate|success\w*)\b', 'thừa kế'),
    (r'\b(?:ly hôn|kết hôn)\b', r'\b(?:divorc\w*|marri\w*|marry|wedding\w*|spous\w*)\b', 'hôn nhân'),
    (r'\b(?:gia súc|gia cầm)\b', r'\b(?:livestock|cattle|cows?|pigs?|poultry|chickens?|animals?|herd\w*|flock\w*)\b', 'vật nuôi'),
    (r'\b(?:bác bỏ đề xuất|bị bác bỏ)\b', r'\b(?:reject\w*|refus\w*|declin\w*|turned? down|vot\w+ down|dismiss\w*|not|den(?:y|ied)|overrul\w*)\b', 'bác bỏ'),
    (r'\b(?:ba tháng đầu(?: năm)?|quý (?:một|1|I))\b', r'\b(?:first quarter|q1|first three months|january|march|initial)\b', 'quý một'),
    (r'\b(?:ba tháng cuối(?: năm)?|quý (?:bốn|tư|4|IV))\b', r'\b(?:fourth quarter|last quarter|q4|last three months|final quarter|october|december)\b', 'quý bốn'),
    (r'\b(?:quý (?:hai|2|II))\b', r'\b(?:second quarter|q2|april|june)\b', 'quý hai'),
    (r'\b(?:quý (?:ba|3|III))\b', r'\b(?:third quarter|q3|july|september)\b', 'quý ba'),
    (r'\b(?:(?:mức độ |thể |bị )nhẹ)\b', r'\b(?:mild\w*|light\w*|minor|slight\w*|low)\b', 'nhẹ'),
    (r'\b(?:hồi phục hoàn toàn|khỏi hẳn)\b', r'\b(?:recover\w*|cured?|healed|heal)\b', 'hồi phục'),
    (r'\b(?:tử vong|qua đời|thiệt mạng)\b', r'\b(?:death\w*|dea?d|die[sd]?|dying|fatal\w*|mortal\w*|kill\w*|decease\w*|passed away|lethal)\b', 'tử vong'),
    (r'\b(?:vĩnh viễn)\b', r'\b(?:permanent\w*|forever|perpetual\w*|indefinite\w*|never|for good|irrevocabl\w*|lifetime|for life)\b', 'vĩnh viễn'),
    (r'\b(?:tạm thời)\b', r'\b(?:tempor\w*|interim|provisional\w*|until|while|short-term|pending|suspend\w*|pause\w*|for now)\b', 'tạm thời'),
    (r'\b(?:bí mật)\b', r'\b(?:secret\w*|confidential\w*|non-?disclosure|undisclosed|private)\b', 'bí mật'),
    (r'\b(?:bắt buộc)\b', r'\b(?:mandator\w*|must|requir\w*|compulsor\w*|oblig\w*|have to|has to|shall|need\w*|necessar\w*|only|enforce\w*)\b', 'bắt buộc'),
    (r'\b(?:tự nguyện)\b', r'\b(?:voluntar\w*|volunteer\w*|optional\w*|willing\w*)\b', 'tự nguyện'),
    (r'\b(?:trực tuyến)\b', r'\b(?:online|web\w*|internet|remote\w*|virtual\w*|e-?learning|zoom|video|portal|digital\w*|google meet|teams)\b', 'trực tuyến'),
    (r'\b(?:qua email|bằng email|thư điện tử)\b', r'\b(?:e-?mail\w*)\b', 'email'),
    (r'(?<=\d )trường\b(?! hợp)', r'\b(?:fields?|schools?|universit\w*|colleges?)\b', 'trường'),
    (r'\bthể dục\b', r'\b(?:gym\w*|fitness|sports?|physical|workouts?|aerobics?|yoga|athlet\w*)\b', 'thể dục'),
    (r'\bkhám phá\b', r'\b(?:explor\w*|discover\w*|find\w*|investigat\w*|uncover\w*)\b', 'khám phá'),
    (r'\bphó (?:chủ tịch|giám đốc|thư ký|ban|trưởng|tổng)\b', r'\b(?:vice|deput\w*|assistant|sub-?\w*|under-?\w*)\b', 'phó'),
    (r'\bhọ hàng\b', r'\b(?:relativ\w*|famil\w*|kin)\b', 'họ hàng'),
    (r'\bsáng chế\b', r'\b(?:patent\w*|invent\w*)\b', 'sáng chế'),
    (r'\b(?:âm nhạc|tiếng nhạc|bản nhạc|nhạc)\b', r'\b(?:music\w*|songs?|audio|sounds?|concerts?|bands?|playlist\w*|melod\w*|orchestra\w*)\b', 'nhạc'),
    (r'\bvé\b', r'\b(?:tickets?|pass(?:es)?|admission|fares?|entry|seats?)\b', 'vé'),
    (r'\bcon chó\b|\bchó\b', r'\b(?:dogs?|pupp\w*|canine\w*|pets?|animals?)\b', 'chó'),
    (r'\bcon mèo\b|\bmèo\b', r'\b(?:cats?|kittens?|feline\w*|pets?|animals?)\b', 'mèo'),
    (r'\bpháo hoa\b', r'\b(?:fireworks?|pyrotechn\w*)\b', 'pháo hoa'),
    (r'\b(?:bãi|chỗ) (?:đỗ|đậu|giữ) xe\b', r'\b(?:park\w*|garage\w*|bays?|lots?)\b', 'bãi đỗ xe'),
    (r'\bchìa khóa\b', r'\b(?:keys?|fobs?|locks?)\b', 'chìa khóa'),
    (r'\b(?:nhà|phòng) bếp\b', r'\b(?:kitchen\w*|cook\w*|pantry|canteen)\b', 'nhà bếp'),
    (r'\b(?:hồ|bể) bơi\b', r'\b(?:pools?|swim\w*)\b', 'hồ bơi'),
    (r'\bthang máy\b', r'\b(?:lifts?|elevators?)\b', 'thang máy'),
    (r'\b(?:thang cuốn|cầu thang cuốn)\b', r'\bescalators?\b', 'thang cuốn'),
    (r'\bcầu thang(?! cuốn)\b', r'\b(?:stair\w*|steps?|flight)\b', 'cầu thang'),
    (r'\b(?:băng tải|băng chuyền)\b', r'\b(?:convey\w*|belts?)\b', 'băng tải'),
    (r'\b(?:phía|miền|hướng|khu vực) bắc\b', r'\bnorth\w*\b', 'phía bắc'),
    (r'\b(?:phía|miền|hướng|khu vực) nam\b', r'\bsouth\w*\b', 'phía nam'),
    (r'\b(?:phía|hướng) đông\b', r'\b(?:east\w*|north-?east\w*|south-?east\w*)\b', 'phía đông'),
    (r'\b(?:phía|hướng) tây\b', r'\b(?:west\w*|north-?west\w*|south-?west\w*)\b', 'phía tây'),
    (r'\bcửa sổ\b', r'\bwindow\w*\b', 'cửa sổ'),
    (r'\bthư viện\b', r'\blibrar\w*\b', 'thư viện'),
    (r'\bđồng phục\b', r'\b(?:uniform\w*|dress|workwear|clothing)\b', 'đồng phục'),
    (r'\bxe đạp\b', r'\b(?:bicycl\w*|bikes?|cycl\w*)\b', 'xe đạp'),
    (r'\bxe máy\b', r'\b(?:motor\w*|scooters?|mopeds?|bikes?)\b', 'xe máy'),
    (r'\bnhà thờ\b', r'\b(?:church\w*|chapel\w*|cathedral\w*|parish)\b', 'nhà thờ'),
    (r'\bbảo tàng\b', r'\bmuseum\w*\b', 'bảo tàng'),
    (r'\bsân bay\b', r'\b(?:airport\w*|airfield\w*)\b', 'sân bay'),
    (r'\bquân đội\b', r'\b(?:army|militar\w*|armed|soldier\w*|troops?)\b', 'quân đội'),
    (r'\bbầu cử\b', r'\b(?:elect\w*|vot\w*|ballot\w*|poll\w*)\b', 'bầu cử'),
))

# What the English sentence decides: how the Vietnamese one has to show it. Only words without which the rest is not true.
_WRITTEN_NEEDS = tuple((re.compile(written, re.I), re.compile(shown, re.I), meant) for written, shown, meant in (
    (r'\d ?% (?:less|off|lower|fewer|cheaper|discount|reduction)\b|\bdiscount of \d', r'\b(?:giảm|ít|rẻ|bớt|chiết khấu|ưu đãi|thấp|trừ)\b', 'được giảm'),
    (r'\bonly (?:if|when|where|in case)\b|\bonly .{3,60}? (?:if|when)\b', r'\bchỉ\b|\btrừ\b|\bmới\b|\bnếu (?:không|chưa)\b|\bvới điều kiện\b', 'chỉ khi'),
    (r'≥|\b(?:at least|no less than|not less than|a minimum of|no fewer than)\b', r'\b(?:ít nhất|tối thiểu|trở lên|không dưới|không ít|không kém|đủ|trên|từ)\b|≥|>', 'ít nhất'),
    (r'≤|\b(?:at most|no more than|not more than|a maximum of|not exceed\w*)\b', r'\b(?:tối đa|không quá|không vượt|không hơn|nhiều nhất|trở xuống|dưới|trong|đến|tới|giới hạn)\b|≤|<', 'tối đa'),
    (r'\b(?:earlier|previous|preceding) (?!than)', r'\b(?:trước|cũ|đã|từng)\b', 'lần trước'),
    (r'\bbefore\b(?! (?:tax|and))', r'\btrước\b|\bsớm\b|\bchưa\b|\bđến khi\b|\bmới\b|\bđể\b', 'trước khi'),
    (r'\b(?:less|fewer) than \S+ (?:\S+ )?(?:minutes?|hours?|days?|weeks?|months?|years?)\b', r'\b(?:dưới|chưa (?:đầy|đủ|đến|tới)|ít hơn|không (?:đủ|đầy|quá)|trong vòng|sát|muộn hơn|ngắn hơn|nhỏ hơn|kém)\b|<', 'dưới, chưa đầy'),
    (r'\bbetween (?:the )?\d[^.;]*? and (?:the )?\d', r'\btừ\b.*\bđến\b|\bgiữa\b|\bkhoảng\b|\d ?[–-] ?\d', 'từ … đến'),
    (r'\bby (?:the end of |the )?(?:\d{1,2} )?(?:january|february|march|april|may|june|july|august|september|october|november|december|monday|tuesday|wednesday|thursday|friday|saturday|sunday)\b', r'\b(?:trước|muộn nhất|chậm nhất|trễ nhất|đến|hạn|không quá|tới|cho tới|chậm hơn|muộn hơn|trong|quá)\b', 'chậm nhất là'),
    (r'\bunless\b', r'\btrừ\b|\bngoại trừ\b|\bnếu không\b|\bnếu (?:\S+ ){1,8}?(?:không|chưa)\b|\b(?:không|chưa)\b.*\bnếu\b|\bchỉ\b|\bkhi (?:\S+ ){0,5}?(?:không|chưa)\b|\bcho đến khi\b', 'trừ khi'),
    (r'\b(?:removed|deleted|withdrawn|excluded|dropped)\b(?! (?:by|from) (?:default|cache))', r'\b(?:loại|bỏ|xóa|xoá|gỡ|rút|trừ|hủy|ngoại|không (?:tính|bao gồm|gồm|còn|dùng|có)|dỡ|tháo|cắt|lấy)\b', 'đã bị loại bỏ'),
    (r'\b(?:cancel\w*|postpon\w*|suspend\w*)\b', r'\b(?:hủy|huỷ|hoãn|dời|lùi|tạm|ngừng|dừng|ngưng|đình chỉ|bỏ|đóng băng|khóa|chấm dứt)\b', 'hủy hoặc hoãn'),
    (r"\bat (?:the |your |his |her |its |their )?(?:own |\w+'s? )?(?:expense|cost)\b(?! of)", r'\bchịu\b|\btự (?:trả|chi)|\bchi phí (?:của|do|thuộc)\b|\bphải (?:trả|chi)\b|\bbằng (?:chi phí|tiền)\b|\bdo .{2,20} (?:trả|chi)\b', 'ai phải chịu chi phí'),
    (r'\bdesign\b', r'\b(?:thiết kế|soạn|xây dựng|dựng|lập|mẫu|kiểu|bố cục)\b', 'thiết kế'),
    (r'\b(?:prohibited|forbidden|banned)\b', r'\b(?:không|cấm|chưa|chỉ|nghiêm|chẳng)\b', 'bị cấm'),
    (r'\b(?:refused|rejected|declined|not (?:accepted|admitted|approved))\b', r'\b(?:không|từ chối|bác|cấm|chưa|loại|chỉ|trừ)\b', 'bị từ chối'),
    (r'\bchief executive\b|\bCEO\b', r'\bgiám đốc\b|\bceo\b|\bđiều hành\b', 'tổng giám đốc'),
    (r'\bagreed? to (?!pay)|\bplan(?:s|ned)? to\b|\bpropos\w+ to\b|\bintends? to\b|\bexpected to\b|\baims? to\b', r'\b(?:đồng ý|nhất trí|thống nhất|sẽ|kế hoạch|dự|đề xuất|đề nghị|chấp thuận|quyết định|muốn|định|nhằm|mục tiêu|cam kết|hướng|thỏa thuận|cần|phải|mong|để)\b', 'mới là dự định hoặc đồng ý'),
    (r'\bonly (?:when|if|with|by|after|for|to|in|on|the|be|\d)|\b(?:may|can|must|is|are|be) only\b|\bonly be\b', r'\b(?:chỉ|duy nhất|mới|riêng|trừ|không|phải|cần|bắt buộc)\b', 'chỉ'),
))
_BEFORE_AFTER = ((re.compile(r'\bbefore\b|\bprior to\b|\bahead\b', re.I), re.compile(r'\bafter\b|\blater\b|\bfollowing\b|\bfrom\b|\bsince\b|\bthen\b|\bupon\b|\bpast\b|\bonce\b|\bwhen\b', re.I)),)
_WITHIN = re.compile(r'\bwithin (?:the |a )?(?:first |next |last )?(\d+|[a-z]+)\b', re.I)

_DAYS = dict(monday=r'thứ (?:hai|2)', tuesday=r'thứ (?:ba|3)', wednesday=r'thứ (?:tư|4)', thursday=r'thứ (?:năm|5)', friday=r'thứ (?:sáu|6)', saturday=r'thứ (?:bảy|7)', sunday=r'chủ nhật')
_WRITTEN_DAYS = {name: re.compile(rf'\b(?:{day}s?|{day.capitalize()}s?|{day[:3].capitalize()}|{day[:4].capitalize()}s?)\b') for day, name in _DAYS.items()}
_ANY_DAY = re.compile(r'\b(?:thứ (?:hai|ba|tư|năm|sáu|bảy|[2-7])|chủ nhật)\b(?! (?:của|trong|liên|là|về))', re.I)
_SPELT = dict(ba=3, bốn=4, năm=5, sáu=6, bảy=7, tám=8, chín=9, mười=10)
_ENGLISH = {word: value for value, words in {2: 'two second twice both double pair either', 3: 'three third thrice triple', 4: 'four fourth quarter', 5: 'five fifth', 6: 'six sixth', 7: 'seven seventh',
            8: 'eight eighth', 9: 'nine ninth', 10: 'ten tenth', 11: 'eleven', 12: 'twelve dozen', 15: 'fifteen', 20: 'twenty', 30: 'thirty'}.items() for word in words.split()}
_NOT_COUNTED = re.compile(r'\b(?:tháng|thứ|quý|mồng|mùng|ngày|lớp|chương|mục|số) (?:ba|bốn|năm|sáu|bảy|tám|chín|mười)\b|\b(?:năm|chín|ba) (?:nay|sau|trước|tới|ngoái|đó|này|\d+|mẹ|muồi|tài chính|học|dương|âm)\b'
                          r'|\b(?:một|mỗi|hằng|hàng|trong|cả|vào|đầu|cuối|giữa|nhiều|từng|theo|của|các|những|\d+|[^\W\d_]+ mỗi) năm\b|\bnăm(?=[.,;:)]|$)', re.I)
_EACH = re.compile(r'\b(?:mỗi|từng)\b([^.;:]*?\d[\d.,]*)', re.I)
_PER = re.compile(r'\b(?:each|every|per|apiece|respective\w*|individual\w*|single|daily|weekly|monthly|quarterly|annual\w*|yearly|hourly|one|both|all|any|an? (?:\w+ )?(?:day|week|month|year|hour|minute|second|person|quarter|night|time|member|visit|unit|piece|item|head))\b|/', re.I)

_DENIED = re.compile(r"\b(?:not|no|never|cannot|without|unless|except\w*|neither|nor|none|nothing|nobody|refus\w*|reject\w*|forbid\w*|forbidden|prohibit\w*|ban(?:ned|s)?|den(?:y|ied|ies)|declin\w*|exclud\w*|lack\w*|fail\w*|non-?\w*|"
                     r"un[a-z]{4,}|in(?:valid|active|complete|eligible|correct|accessible|sufficient)|otherwise|only|free|otherwise|stop\w*|prevent\w*|avoid\w*|miss\w*|less|instead|rather|out of|off|pending|remain\w*|empty|absen\w*|disab\w*|waiv\w*|hidden|loses?|lost|limit\w*|irrevocabl\w*|void|neither|barely|hardly|any\w* else|zero|skip\w*|ignor\w*|block\w*|closed?|ends?|before)\b|n't\b|\b0\b", re.I)
_NEGATION = re.compile(r"\b(?:not|never|cannot|no (?!later|more|less|fewer|longer than|\d))\b|n't\b", re.I)
_NOT_ONLY = re.compile(r'\bnot (?:only|just|more|less|fewer|later|exceed\w*|to exceed|greater|be (?:more|less|greater|higher|lower|later|longer|below|above))\b', re.I)
_VN_NOT = re.compile(r'\b(?:không|chưa|chẳng|cấm|đừng)\b', re.I)
_VN_NOT_PHRASE = re.compile(r'\bkhông (?:quá|hơn|dưới|kém|vượt|gian|khí|lưu|trung|muộn|chậm|sớm|ít|nhiều|chỉ|những|mất|tính|tốn|thu)\b|\bhàng không\b|\bnếu không\b|\bhay không\b', re.I)
_VN_DENIED = re.compile(r'\b(?:không|chưa|chẳng|cấm|đừng|trừ|ngoại|tránh|miễn|thiếu|hết|từ chối|bác|chỉ|dưới|loại|bỏ|ngừng|dừng|mất|chối|vắng|trống|nghiêm)\b', re.I)


def _figures(text):
    """Every figure of an English sentence, written in digits or letters."""
    digits = {float(found.replace(',', '')) for found in re.findall(r'\d+(?:,\d{3})*(?:\.\d+)?', text)}
    return digits | {float(_ENGLISH[word]) for word in re.findall(r'[a-z]+', text.casefold()) if word in _ENGLISH}


def merged(text, written):
    """A figure or a name that stands in another sentence of the source: two sentences made one easily say what neither does."""
    figures = re.sub(r'(?<=\d)\s*[–/-]\s*(?=\d)', ' ', text), re.sub(r'(?<=\d)\s*[–/-]\s*(?=\d)', ' ', written)
    if evidence_numbers(figures[0]) - evidence_numbers(figures[1]) - {str(int(figure)) for figure in _figures(written) if figure == int(figure)} - month_numbers(written):
        return True
    names = {word for word in re.findall(r'(?<![.!?:] )(?<!^)\b[A-Z][A-Za-z]{2,}\b', text) if not vietnamese_word(word)}
    return any(name.casefold() not in written.casefold() for name in names)


def _clauses(text):
    return re.split(r'[;:()]|(?<=[a-z\d])\. |, (?=(?:and|but|while) )', text)


def _miscounted(text, written):
    counted = _NOT_COUNTED.sub(' ', text)
    known = _figures(written)
    for match in re.finditer(rf'\b({"|".join(_SPELT)})\b(?= [^\W\d_])', counted, re.I):
        if _SPELT[match[1].casefold()] not in known:
            return match[1]
    return ''


def _each(text, written):
    """"64 features, 361 test cases" is no "mỗi tính năng có 361 ca": the figure has to stand with "each" or "per"."""
    for match in _EACH.finditer(text):
        for figure in evidence_numbers(match[1]):
            clauses = [clause for clause in _clauses(written) if figure in evidence_numbers(clause)]
            if clauses and not any(_PER.search(clause) for clause in clauses):
                return ' '.join(match[0].split())
    return ''


def changed(text, written, around=''):
    """What the reader of `text` would wrongly believe, as a hint for a second try; '' when nothing shows it.

    written: the English sentence it was made from; around: its heading, for words like "liên hệ" that may come from there.
    """
    whole = f'{around} {written}'
    if found := _each(text, written):
        return f'Nguồn không nói “{found}”: đó là số tổng, không phải của mỗi cái.'
    if found := _miscounted(text, written):
        return f'Nguồn không có số “{found}”, giữ đúng số của nguồn.'
    if (first := re.search(r'\bfirst (\d+|[a-z]+)\b', written, re.I)) and re.search(r'\bđầu tiên\b', text, re.I):
        count = first[1] if first[1].isdigit() else str(_ENGLISH.get(first[1].casefold(), ''))
        if count and count not in evidence_numbers(text) and not any(re.search(rf'\b{word}\b', text, re.I) for word, value in (*_SPELT.items(), ('hai', 2)) if str(value) == count):
            return f'Nguồn nói “{first[0]}”, phải ghi rõ số {count}.'
    if _ANY_DAY.search(text) and (days := [name for name, day in _WRITTEN_DAYS.items() if day.search(written)]):
        told = [name for name in _DAYS.values() if re.search(rf'\b{name}\b', text, re.I)]
        if set(days) - set(told) or set(told) - set(days) and not re.search(r'\bweek', written, re.I):
            return f'Nguồn nói {" và ".join(f"“{name.replace("(?:", "").replace(")", "").split("|")[0]}”" for name in days)}, giữ đúng ngày trong tuần.'
    if re.search(r'\b(?:first|second|third|fourth|last|every|each) (?:Mon|Tues|Wednes|Thurs|Fri|Satur|Sun)day\b', written) and not _ANY_DAY.search(text):
        return 'Nguồn nói rõ là thứ mấy trong tuần, phải ghi ra.'
    if (lasting := re.search(r'\bfor (?:up to )?(\d+)\b', written)) and re.search(rf'\btừ {lasting[1]} (?:phút|giờ|ngày|tuần|tháng|năm)\b(?!.*\b(?:đến|tới)\b)', text, re.I):
        return f'Nguồn nói “trong {lasting[1]}”, không phải “từ {lasting[1]}”.'
    for said, needed, meant in _SAID_ONLY_IF:
        if said.search(text) and not needed.search(whole):
            return f'Nguồn không nói “{meant}”, viết đúng điều nguồn nói.'
    for needs, shown, meant in _WRITTEN_NEEDS:
        if needs.search(written) and not shown.search(text):
            return f'Nguồn nói “{meant}”, phải giữ ý này.'
    # "Dismantling before the closing hour is fined": neither "sau giờ đóng cửa" nor no time at all.
    before, after = _BEFORE_AFTER[0]
    if before.search(written) and not after.search(written) and re.search(r'\bsau (?:khi|giờ|ngày|\d)', text, re.I) and not re.search(r'\btrước\b', text, re.I):
        return 'Nguồn nói “trước”, không phải “sau”.'
    if after.search(written) and not before.search(written) and re.search(r'\btrước (?:khi|giờ|\d)', text, re.I) and not re.search(r'\bsau\b|\bkể từ\b', text, re.I) and re.search(r'\bafter\b', written, re.I):
        return 'Nguồn nói “sau”, không phải “trước”.'
    if (within := _WITHIN.search(written)) and re.search(rf'\bsau (?:khoảng )?{within[1]}\b', text, re.I):
        return f'Nguồn nói “trong vòng {within[1]}”, không phải “sau {within[1]}”.'
    if (more := re.search(r'\bmore than (?:\w+ )?(\d+)\b', written, re.I)) and re.search(rf'\b(?:ít nhất|tối thiểu) (?:là )?{more[1]}\b', text, re.I):
        return f'Nguồn nói “hơn {more[1]}”, không phải “ít nhất {more[1]}”.'
    # Yes and no.
    if _NEGATION.search(_NOT_ONLY.sub(' ', written)) and not _VN_DENIED.search(text):
        return 'Nguồn nói “không”, phải giữ ý phủ định này.'
    if _VN_NOT.search(_VN_NOT_PHRASE.sub(' ', text)) and not _DENIED.search(written):
        return 'Nguồn không phủ định, bỏ chữ “không”.'
    return ''
