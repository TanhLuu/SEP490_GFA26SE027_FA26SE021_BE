"""Extended benchmark cases: eight more industries, 19 candidates each (run.py --extended adds them to cases.py).

Written before the first run and not adjusted to its results, so they measure how the matching rules, tuned on
cases.py, carry over to products they were not tuned on. Same conventions as cases.py (expect Y / P / N). Trade
conditions are not asserted here (cases.py covers them); a few order goals check ranking by budget and quantity.

Synthetic data only: no user data, no real companies (brand names only as product descriptions).
"""
from cases import NO_CATEGORY, variants

UNITS = {
    'mét': dict(id='0b1f8d1e-1d2a-4c1e-9a10-000000000011'),
    'chuyến': dict(id='0b1f8d1e-1d2a-4c1e-9a10-000000000012'),
    'cái': dict(id='0b1f8d1e-1d2a-4c1e-9a10-000000000013'),
}


def category(code, name, parent, parent_name):
    return dict(cat=code, cat_name=name, parent=parent, parent_name=parent_name)


FOOD = ('FOOD_AGRI', 'Nông sản và thực phẩm')
COFFEE = category('FOOD_COFFEE', 'Cà phê', *FOOD)
TEA = category('FOOD_TEA', 'Trà', *FOOD)
RICE = category('FOOD_RICE', 'Gạo', *FOOD)
SAUCE = category('FOOD_SAUCE', 'Gia vị và nước chấm', *FOOD)
FOOD_EQUIPMENT = category('FOOD_EQUIPMENT', 'Thiết bị chế biến thực phẩm', *FOOD)
BUILD = ('CONSTRUCTION', 'Vật liệu xây dựng')
STEEL = category('CONSTRUCTION_STEEL', 'Thép', *BUILD)
CEMENT = category('CONSTRUCTION_CEMENT', 'Xi măng', *BUILD)
PAINT = category('CONSTRUCTION_PAINT', 'Sơn', *BUILD)
MACHINE = category('MACHINERY_INDUSTRIAL', 'Máy công nghiệp', 'MACHINERY', 'Máy móc và thiết bị')
ELECTRIC = ('ELECTRICAL', 'Thiết bị điện')
CABLE = category('ELECTRICAL_CABLE', 'Dây và cáp điện', *ELECTRIC)
LIGHTING = category('ELECTRICAL_LIGHTING', 'Chiếu sáng', *ELECTRIC)
SWITCHGEAR = category('ELECTRICAL_SWITCHGEAR', 'Tủ điện và thiết bị đóng cắt', *ELECTRIC)
LOGISTICS = ('LOGISTICS', 'Logistics và kho bãi')
TRANSPORT = category('LOGISTICS_TRANSPORT', 'Vận tải', *LOGISTICS)
WAREHOUSE = category('LOGISTICS_WAREHOUSE', 'Kho bãi', *LOGISTICS)
CUSTOMS = category('LOGISTICS_CUSTOMS', 'Thủ tục hải quan', *LOGISTICS)
TEXTILE = ('TEXTILE', 'Dệt may')
FABRIC = category('TEXTILE_FABRIC', 'Vải', *TEXTILE)
GARMENT = category('TEXTILE_GARMENT', 'May mặc', *TEXTILE)
SERVICE = ('BUSINESS_SERVICE', 'Dịch vụ doanh nghiệp')
SOFTWARE = category('BUSINESS_SERVICE_SOFTWARE', 'Phần mềm và công nghệ', *SERVICE)
ACCOUNTING = category('BUSINESS_SERVICE_ACCOUNTING', 'Kế toán và thuế', *SERVICE)
TRAINING = category('BUSINESS_SERVICE_TRAINING', 'Đào tạo', *SERVICE)
IT_HARDWARE = category('IT_HARDWARE', 'Thiết bị tin học', 'IT', 'Công nghệ thông tin')
PACKAGING = ('PACKAGING', 'Bao bì và in ấn')
CARTON = category('PACKAGING_CARTON', 'Thùng carton', *PACKAGING)
PAPER = category('PACKAGING_PAPER', 'Bao bì giấy', *PACKAGING)
PLASTIC_PACK = category('PACKAGING_PLASTIC', 'Bao bì nhựa', *PACKAGING)
PRINTING = category('PACKAGING_PRINTING', 'Dịch vụ in ấn', *PACKAGING)

HCM = 'Quận Bình Tân, TP. Hồ Chí Minh'
TERM = dict(basis='PER_UNIT', start='2027-01-05', end='2027-03-31')


def text(title, spec='', description=''):
    return dict(title=title, spec=spec, description=description)


# 4. BUY: roasted Robusta beans ---------------------------------------------------------------------------------------
COFFEE_BUY = dict(direction='BUY', **text('Cần mua cà phê hạt Robusta rang mộc', 'Rang vừa, sàng 16, độ ẩm dưới 5%',
    'Chuỗi quán cà phê cần nguồn Robusta rang mộc nguyên hạt ổn định, giao tại kho Thủ Đức.'), **COFFEE,
    qty=2000, unit='kg', price=180000, **TERM, location='TP. Thủ Đức, TP. Hồ Chí Minh')
COFFEE_OFFER = dict(direction='SELL', **text('Cà phê Robusta rang mộc nguyên hạt', 'Rang vừa, sàng 16, độ ẩm 3-4%',
    'Xưởng rang tại Buôn Ma Thuột, đóng bao 1 kg, giao hàng toàn quốc.'), **COFFEE,
    qty=5000, unit='kg', price=170000, **TERM, location='TP. Buôn Ma Thuột, Đắk Lắk')
COFFEE_CANDIDATES = variants(COFFEE_OFFER, [
    ('C01', 'Sản phẩm', 'Y', 'Trùng khớp (đối chứng)', {}),
    ('C02', 'Sản phẩm', 'Y', 'Cách viết khác', text('Cà phê hạt Robusta Đắk Lắk rang mộc', 'Rang vừa, sàng 16')),
    ('C03', 'Sản phẩm', 'Y', 'Bài bán viết tiếng Anh', text('Roasted Robusta coffee beans', 'Medium roast, screen 16',
        'Whole roasted Robusta beans from Dak Lak, 1 kg bags.')),
    ('C04', 'Sản phẩm', 'Y', 'Viết không dấu', text('Ca phe Robusta rang moc nguyen hat', 'Rang vua, sang 16')),
    ('C05', 'Danh mục', 'Y', 'Không chọn danh mục', dict(NO_CATEGORY)),
    ('C06', 'Sản phẩm', 'P', 'Giống cà phê khác (Arabica)', text('Cà phê hạt Arabica rang mộc', 'Rang vừa, Cầu Đất')),
    ('C07', 'Sản phẩm', 'P', 'Cà phê nhân xanh chưa rang', text('Cà phê nhân xanh Robusta', 'Sàng 16, độ ẩm 12%')),
    ('C08', 'Sản phẩm', 'P', 'Cà phê bột xay sẵn', text('Cà phê bột Robusta xay sẵn', 'Xay mịn pha phin')),
    ('C09', 'Sản phẩm', 'N', 'Máy rang cà phê', dict(**text('Máy rang cà phê 5 kg/mẻ', 'Công suất 5 kg/mẻ, gas'), **FOOD_EQUIPMENT)),
    ('C10', 'Sản phẩm', 'N', 'Ly giấy đựng cà phê (khác ngành)', dict(**text('Ly giấy đựng cà phê 12oz', 'In logo theo yêu cầu'), **PAPER)),
    ('C11', 'Sản phẩm', 'N', 'Trà (cùng nhóm, khác danh mục)', dict(**text('Trà ô long Lâm Đồng', 'Túi 500 g'), **TEA)),
    ('C12', 'Sản phẩm', 'N', 'Cà phê hòa tan (cùng danh mục)', text('Cà phê hòa tan 3 in 1', 'Hộp 20 gói')),
    ('C13', 'Sản phẩm', 'N', 'Phin pha cà phê (phụ kiện)', text('Phin pha cà phê inox', 'Phin 100 ml')),
    ('C14', 'Sản phẩm', 'N', 'Nhồi từ khóa: túi đựng cà phê', dict(**text('Túi zip đựng cà phê có van một chiều', 'Túi 1 kg',
        'Phù hợp đựng cà phê hạt Robusta rang mộc, cà phê Arabica.'), **PLASTIC_PACK)),
    ('C15', 'Sản phẩm', 'Y', 'Robusta sơ chế honey rang mộc', text('Cà phê Robusta Honey rang mộc', 'Sơ chế honey, rang vừa')),
    ('C16', 'Số lượng', 'Y', 'Chỉ có 500 kg', dict(qty=500)),
    ('C17', 'Danh mục', 'Y', 'Chọn danh mục lân cận (Trà)', dict(**text('Cà phê Robusta rang mộc', 'Rang vừa'), **TEA)),
    ('C18', 'Sản phẩm', 'N', 'Dịch vụ đào tạo pha chế', dict(**text('Đào tạo pha chế cà phê cho quán', 'Khóa 10 buổi'), **TRAINING)),
    ('C19', 'Giá', 'Y', 'Giá cao hơn ngân sách', dict(title='Hạt cà phê rang Robusta 100%', price=220000)),
])
COFFEE_GOALS = [('C01', 'C19', 'Trong ngân sách xếp trên vượt ngân sách')]

# 5. SELL: hot-rolled steel coil ---------------------------------------------------------------------------------------
STEEL_SELL = dict(direction='SELL', **text('Thép cuộn cán nóng SS400', 'Dày 2-12 mm, khổ 1250-1500 mm, mác SS400',
    'Phân phối thép cuộn cán nóng nhập khẩu và trong nước, giao tận công trình.'), **STEEL,
    qty=200, unit='Tấn', price=15000000, **TERM, location='TP. Thuận An, Bình Dương')
STEEL_NEED = dict(direction='BUY', **text('Cần mua thép cuộn cán nóng SS400', 'Dày 3 mm, khổ 1250 mm',
    'Xưởng cơ khí cần mua thép cuộn cán nóng để xẻ băng.'), **STEEL,
    qty=30, unit='Tấn', price=15500000, **TERM, location='TP. Dĩ An, Bình Dương')
STEEL_CANDIDATES = variants(STEEL_NEED, [
    ('S01', 'Sản phẩm', 'Y', 'Trùng khớp (đối chứng)', {}),
    ('S02', 'Sản phẩm', 'Y', 'Viết tắt HRC', text('Thu mua thép cuộn HRC SS400', 'Dày 3 mm')),
    ('S03', 'Sản phẩm', 'Y', 'Bên mua viết tiếng Anh', text('Buying hot rolled steel coil SS400', '3 mm thickness, 1250 mm width')),
    ('S04', 'Sản phẩm', 'Y', 'Viết không dấu', text('Can mua thep cuon can nong', 'Day 3 mm')),
    ('S05', 'Sản phẩm', 'P', 'Mác thép khác (Q345)', text('Cần mua thép cuộn cán nóng Q345', 'Dày 4 mm')),
    ('S06', 'Sản phẩm', 'N', 'Thép cán nguội', text('Cần mua thép cuộn cán nguội', 'Dày 1 mm, SPCC')),
    ('S07', 'Sản phẩm', 'N', 'Thép hộp mạ kẽm', text('Cần mua thép hộp mạ kẽm 40x80', 'Dày 1,4 mm')),
    ('S08', 'Sản phẩm', 'N', 'Tôn lạnh mạ màu', text('Cần mua tôn lạnh mạ màu', 'Dày 0,4 mm')),
    ('S09', 'Sản phẩm', 'N', 'Máy xả băng thép', dict(**text('Cần mua máy xả băng thép cuộn', 'Khổ 1500 mm'), **MACHINE)),
    ('S10', 'Sản phẩm', 'N', 'Thuê xe cẩu (khác ngành)', dict(**text('Thuê xe cẩu nâng cuộn thép', 'Cẩu 25 tấn'), **TRANSPORT)),
    ('S11', 'Danh mục', 'Y', 'Không chọn danh mục', dict(NO_CATEGORY)),
    ('S12', 'Sản phẩm', 'Y', 'Ghi độ dày kiểu "ly"', text('Cần mua thép cuộn cán nóng dày 3 ly', 'Khổ 1250')),
    ('S13', 'Sản phẩm', 'N', 'Thép thanh vằn', text('Cần mua thép thanh vằn D16 CB400', 'Cây 11,7 m')),
    ('S14', 'Sản phẩm', 'N', 'Phế liệu thép', text('Cần mua phế liệu thép', 'Sắt vụn, thép vụn')),
    ('S15', 'Sản phẩm', 'Y', 'Tìm nhà cung cấp', text('Tìm nhà cung cấp thép cuộn cán nóng số lượng lớn', 'Dày 2-5 mm')),
    ('S16', 'Sản phẩm', 'N', 'Xi măng (cùng nhóm)', dict(**text('Cần mua xi măng PCB40', 'Bao 50 kg'), **CEMENT)),
    ('S17', 'Số lượng', 'Y', 'Cần 300 tấn (nhiều hơn hàng có)', dict(qty=300)),
    ('S18', 'Sản phẩm', 'N', 'Nhồi từ khóa: sơn chống gỉ', dict(**text('Cần mua sơn chống gỉ', 'Thùng 18 lít',
        'Dùng sơn lên thép cuộn cán nóng sau khi xẻ băng.'), **PAINT)),
    ('S19', 'Sản phẩm', 'P', 'Độ dày ngoài khoảng (20 mm)', text('Cần mua thép cuộn cán nóng dày 20 mm', 'Khổ 1500 mm')),
])
STEEL_GOALS = [('S17', 'S01', 'Bên mua lấy nhiều hàng hơn xếp trên')]

# 6. BUY: CVV power cable --------------------------------------------------------------------------------------------
CABLE_BUY = dict(direction='BUY', **text('Cần mua cáp điện CVV 3x2,5', 'Ruột đồng, cách điện PVC, 0,6/1 kV, 3 lõi 2,5 mm2',
    'Nhà thầu cơ điện cần cáp CVV cho công trình nhà xưởng.'), **CABLE,
    qty=2000, unit='mét', price=45000, **TERM, location=HCM)
CABLE_OFFER = dict(direction='SELL', **text('Cáp điện CVV 3x2,5 ruột đồng', 'Ruột đồng, vỏ PVC, 0,6/1 kV',
    'Đại lý cáp điện, giao hàng trong ngày tại TP.HCM.'), **CABLE,
    qty=10000, unit='mét', price=43000, **TERM, location=HCM)
CABLE_CANDIDATES = variants(CABLE_OFFER, [
    ('E01', 'Sản phẩm', 'Y', 'Trùng khớp (đối chứng)', {}),
    ('E02', 'Sản phẩm', 'Y', 'Cách viết khác', text('Dây cáp điện CVV 3 lõi 2,5mm2', 'Ruột đồng, vỏ PVC')),
    ('E03', 'Sản phẩm', 'Y', 'Bài bán viết tiếng Anh', text('CVV power cable 3x2.5 mm2 copper', 'PVC insulated, 0.6/1 kV')),
    ('E04', 'Sản phẩm', 'Y', 'Viết không dấu', text('Cap dien CVV 3x2,5 ruot dong', 'Vo PVC')),
    ('E05', 'Sản phẩm', 'P', 'Tiết diện khác (4x16)', text('Cáp điện CVV 4x16', 'Ruột đồng, vỏ PVC')),
    ('E06', 'Sản phẩm', 'P', 'Cáp CXV (cách điện XLPE)', text('Cáp điện lực CXV 3x2,5', 'Cách điện XLPE')),
    ('E07', 'Sản phẩm', 'N', 'Ống luồn dây điện', text('Ống luồn dây điện PVC phi 20', 'Cây 2,92 m')),
    ('E08', 'Sản phẩm', 'N', 'Đầu cos đồng', text('Đầu cos đồng bấm cáp', 'Cos SC 2,5-16 mm2')),
    ('E09', 'Sản phẩm', 'N', 'Cáp mạng', text('Cáp mạng Cat6 UTP', 'Thùng 305 m')),
    ('E10', 'Sản phẩm', 'N', 'Cáp lõi nhôm', text('Dây cáp điện lõi nhôm AV 2x16', 'Ruột nhôm')),
    ('E11', 'Sản phẩm', 'N', 'Máy bấm cos', dict(**text('Máy bấm cos thủy lực', 'Bấm 16-300 mm2'), **MACHINE)),
    ('E12', 'Sản phẩm', 'N', 'Đèn LED (cùng nhóm)', dict(**text('Bóng đèn LED tuýp 1m2', '18W, ánh sáng trắng'), **LIGHTING)),
    ('E13', 'Danh mục', 'Y', 'Không chọn danh mục', dict(NO_CATEGORY)),
    ('E14', 'Danh mục', 'Y', 'Chọn danh mục lân cận (Chiếu sáng)', dict(**text('Cáp CVV 3x2.5 hàng chính hãng', 'Ruột đồng'), **LIGHTING)),
    ('E15', 'Sản phẩm', 'N', 'Dịch vụ thi công điện', text('Thi công lắp đặt điện nhà xưởng', 'Trọn gói vật tư và nhân công')),
    ('E16', 'Sản phẩm', 'N', 'Phế liệu cáp', text('Bán phế liệu dây cáp điện đồng', 'Cáp cũ tháo dỡ')),
    ('E17', 'Sản phẩm', 'Y', 'Ghi kiểu 3C x 2.5mm2', text('Cáp điện hạ thế CVV 3C x 2.5mm2', '0,6/1 kV')),
    ('E18', 'Giá', 'Y', 'Giá cao hơn ngân sách', dict(price=55000)),
    ('E19', 'Sản phẩm', 'N', 'Tủ điện (cùng nhóm)', dict(**text('Tủ điện điều khiển PLC', 'Lắp theo bản vẽ'), **SWITCHGEAR)),
])
CABLE_GOALS = [('E01', 'E18', 'Trong ngân sách xếp trên vượt ngân sách')]

# 7. BUY: container trucking (service, trips) -------------------------------------------------------------------------
TRUCK_BUY = dict(direction='BUY', **text('Thuê vận chuyển container 40 feet Cát Lái - Bình Dương',
    'Container 40 feet hàng khô, 20 chuyến/tháng',
    'Doanh nghiệp xuất khẩu đồ gỗ cần đối tác kéo container từ cảng Cát Lái về kho Bình Dương.'), **TRANSPORT,
    qty=20, unit='chuyến', price=3500000, **TERM, location='TP. Thủ Dầu Một, Bình Dương')
TRUCK_OFFER = dict(direction='SELL', **text('Dịch vụ vận chuyển container Cát Lái - Bình Dương', 'Xe đầu kéo container 20, 40 feet',
    'Đội xe 30 đầu kéo, chạy tuyến cảng Cát Lái đi Bình Dương, Đồng Nai.'), **TRANSPORT,
    qty=100, unit='chuyến', price=3200000, **TERM, location='TP. Thủ Đức, TP. Hồ Chí Minh')
TRUCK_CANDIDATES = variants(TRUCK_OFFER, [
    ('V01', 'Sản phẩm', 'Y', 'Trùng khớp (đối chứng)', {}),
    ('V02', 'Sản phẩm', 'Y', 'Cách viết khác', text('Nhận kéo container 40 feet từ cảng Cát Lái', 'Hàng khô, đi Bình Dương')),
    ('V03', 'Sản phẩm', 'Y', 'Bài bán viết tiếng Anh', text('Container trucking Cat Lai port to Binh Duong', '20ft and 40ft dry containers')),
    ('V04', 'Sản phẩm', 'Y', 'Viết không dấu', text('Van chuyen container Cat Lai Binh Duong', 'Xe dau keo 40 feet')),
    ('V05', 'Sản phẩm', 'P', 'Tuyến khác (Hải Phòng - Hà Nội)', text('Vận chuyển container Hải Phòng - Hà Nội', 'Container 40 feet')),
    ('V06', 'Sản phẩm', 'N', 'Cho thuê kho', dict(**text('Cho thuê kho bãi gần cảng Cát Lái', 'Kho 2.000 m2'), **WAREHOUSE)),
    ('V07', 'Sản phẩm', 'N', 'Khai báo hải quan', dict(**text('Dịch vụ khai báo hải quan xuất nhập khẩu', 'Thông quan trong ngày'), **CUSTOMS)),
    ('V08', 'Sản phẩm', 'N', 'Bán container cũ', text('Bán container cũ 40 feet làm kho', 'Vỏ container đã qua sử dụng')),
    ('V09', 'Sản phẩm', 'N', 'Xe tải nhỏ chở hàng lẻ', text('Vận chuyển hàng lẻ bằng xe tải 1,5 tấn nội thành', 'Giao trong ngày')),
    ('V10', 'Sản phẩm', 'N', 'Vận chuyển hàng không', text('Vận chuyển hàng không quốc tế', 'Đi Mỹ, châu Âu')),
    ('V11', 'Sản phẩm', 'N', 'Bán xe đầu kéo', dict(**text('Bán xe đầu kéo cũ', 'Đời 2018, 2 cầu'), **MACHINE)),
    ('V12', 'Danh mục', 'Y', 'Không chọn danh mục', dict(NO_CATEGORY)),
    ('V13', 'Sản phẩm', 'Y', 'Viết tắt "cont"', text('Kéo cont 40 hàng khô Cát Lái đi Thủ Dầu Một', 'Xe đầu kéo')),
    ('V14', 'Sản phẩm', 'N', 'Sửa chữa xe đầu kéo', dict(**text('Sửa chữa bảo dưỡng xe đầu kéo', 'Gara tại Bình Dương'), **MACHINE)),
    ('V15', 'Sản phẩm', 'P', 'Container lạnh', text('Vận chuyển container lạnh 40 feet', 'Giữ nhiệt -18 độ C')),
    ('V16', 'Sản phẩm', 'Y', 'Dịch vụ trucking chung', text('Dịch vụ trucking container nội địa', 'Cảng Cát Lái, ICD')),
    ('V17', 'Sản phẩm', 'N', 'Cho thuê xe nâng', dict(**text('Cho thuê xe nâng hàng trong kho', 'Xe nâng 3 tấn'), **WAREHOUSE)),
    ('V18', 'Giá', 'Y', 'Giá cao hơn ngân sách', dict(price=4500000)),
    ('V19', 'Sản phẩm', 'N', 'Đóng gói hàng xuất khẩu', dict(**text('Dịch vụ đóng gói hàng xuất khẩu', 'Đóng thùng, pallet'), **WAREHOUSE)),
])
TRUCK_GOALS = [('V01', 'V18', 'Trong ngân sách xếp trên vượt ngân sách')]

# 8. SELL: 100% cotton fabric -----------------------------------------------------------------------------------------
FABRIC_SELL = dict(direction='SELL', **text('Vải cotton 100% khổ 1,6 m', 'Cotton 100%, định lượng 180gsm, khổ 1,6 m, nhiều màu',
    'Xưởng dệt nhuộm cung cấp vải cotton cho may áo thun, đồ trẻ em.'), **FABRIC,
    qty=10000, unit='mét', price=45000, **TERM, location=HCM)
FABRIC_NEED = dict(direction='BUY', **text('Cần mua vải cotton 100%', 'Định lượng 180gsm, khổ 1,6 m, màu trắng',
    'Xưởng may áo thun cần vải cotton 100% cho đơn hàng tháng 2.'), **FABRIC,
    qty=3000, unit='mét', price=48000, **TERM, location=HCM)
FABRIC_CANDIDATES = variants(FABRIC_NEED, [
    ('F01', 'Sản phẩm', 'Y', 'Trùng khớp (đối chứng)', {}),
    ('F02', 'Sản phẩm', 'Y', 'Vải thun cotton', text('Thu mua vải thun cotton 4 chiều', 'Định lượng 180-200gsm')),
    ('F03', 'Sản phẩm', 'Y', 'Bên mua viết tiếng Anh', text('Buying 100% cotton fabric 180gsm', 'Width 1.6 m, white')),
    ('F04', 'Sản phẩm', 'Y', 'Viết không dấu', text('Can mua vai cotton 100% kho 1m6', 'Mau trang')),
    ('F05', 'Sản phẩm', 'P', 'Vải pha 65/35', text('Cần mua vải cotton 65/35 pha polyester', 'Khổ 1,6 m')),
    ('F06', 'Sản phẩm', 'N', 'Áo thun (thành phẩm)', text('Cần mua áo thun cotton trơn', 'Size S-XL')),
    ('F07', 'Sản phẩm', 'N', 'Sợi cotton (nguyên liệu)', text('Cần mua sợi cotton chải kỹ Ne 30', 'Cuộn 1,89 kg')),
    ('F08', 'Sản phẩm', 'N', 'Vải kaki', text('Cần mua vải kaki may đồng phục', 'Khổ 1,5 m')),
    ('F09', 'Sản phẩm', 'N', 'Máy may công nghiệp', dict(**text('Cần mua máy may công nghiệp', '1 kim, điện tử'), **MACHINE)),
    ('F10', 'Sản phẩm', 'N', 'Chỉ may', text('Cần mua chỉ may polyester', 'Cuộn 5.000 m')),
    ('F11', 'Sản phẩm', 'N', 'Đặt may đồng phục', dict(**text('Đặt may đồng phục công ty', '200 bộ'), **GARMENT)),
    ('F12', 'Danh mục', 'Y', 'Không chọn danh mục', dict(NO_CATEGORY)),
    ('F13', 'Danh mục', 'Y', 'Chọn danh mục lân cận (May mặc)', dict(**text('Cần mua vải cotton 100% may áo thun', '180gsm'), **GARMENT)),
    ('F14', 'Sản phẩm', 'N', 'Vải không dệt', text('Cần mua vải không dệt PP', 'Định lượng 70gsm')),
    ('F15', 'Sản phẩm', 'P', 'Cotton co giãn (pha spandex)', text('Tìm nguồn vải cotton co giãn', 'Cotton spandex')),
    ('F16', 'Sản phẩm', 'N', 'Khăn bông', text('Cần mua khăn bông cotton', 'Khăn 30x50 cm')),
    ('F17', 'Số lượng', 'Y', 'Cần 20.000 m (nhiều hơn hàng có)', dict(qty=20000)),
    ('F18', 'Sản phẩm', 'N', 'In lụa lên vải', dict(**text('Thuê dịch vụ in lụa lên vải', 'In 2 màu'), **PRINTING)),
    ('F19', 'Sản phẩm', 'P', 'Định lượng khác (250gsm)', text('Cần mua vải cotton 100% định lượng 250gsm', 'Khổ 1,6 m')),
])
FABRIC_GOALS = [('F17', 'F01', 'Bên mua lấy nhiều hàng hơn xếp trên')]

# 9. BUY: warehouse management software (service, months) -------------------------------------------------------------
WMS_BUY = dict(direction='BUY', **text('Cần phần mềm quản lý kho cho 3 chi nhánh',
    'Quản lý nhập xuất tồn, mã vạch, báo cáo tồn kho theo chi nhánh',
    'Công ty phân phối cần phần mềm quản lý kho chạy trên web và điện thoại.'), **SOFTWARE,
    qty=12, unit='tháng', price=2000000, **TERM, location=HCM)
WMS_OFFER = dict(direction='SELL', **text('Phần mềm quản lý kho trên nền web', 'Nhập xuất tồn, quét mã vạch, nhiều kho, app di động',
    'Cho thuê phần mềm quản lý kho theo tháng, hỗ trợ triển khai.'), **SOFTWARE,
    qty=12, unit='tháng', price=1500000, **TERM, location=HCM)
WMS_CANDIDATES = variants(WMS_OFFER, [
    ('W01', 'Sản phẩm', 'Y', 'Trùng khớp (đối chứng)', {}),
    ('W02', 'Sản phẩm', 'Y', 'Viết tắt WMS', text('Phần mềm WMS quản lý kho hàng', 'Nhiều kho, mã vạch')),
    ('W03', 'Sản phẩm', 'Y', 'Bài bán viết tiếng Anh', text('Warehouse management software (WMS) cloud', 'Barcode, multi-warehouse')),
    ('W04', 'Sản phẩm', 'Y', 'Viết không dấu', text('Phan mem quan ly kho ban quyen', 'Nhap xuat ton')),
    ('W05', 'Sản phẩm', 'P', 'Phần mềm bán hàng có module kho', text('Phần mềm quản lý bán hàng có module kho', 'POS, tồn kho')),
    ('W06', 'Sản phẩm', 'N', 'Phần mềm kế toán', text('Phần mềm kế toán doanh nghiệp', 'Bản quyền theo năm')),
    ('W07', 'Sản phẩm', 'N', 'Máy quét mã vạch', dict(**text('Máy quét mã vạch cầm tay', 'Không dây'), **IT_HARDWARE)),
    ('W08', 'Sản phẩm', 'N', 'Cho thuê kho bãi', dict(**text('Cho thuê kho bãi chứa hàng', 'Kho 1.000 m2'), **WAREHOUSE)),
    ('W09', 'Sản phẩm', 'N', 'Thiết kế website', text('Dịch vụ thiết kế website bán hàng', 'Giao diện theo yêu cầu')),
    ('W10', 'Sản phẩm', 'N', 'Phần mềm nhân sự', text('Phần mềm quản lý nhân sự chấm công', 'Chấm công khuôn mặt')),
    ('W11', 'Sản phẩm', 'N', 'Khóa học Excel', dict(**text('Khóa học Excel quản lý kho', '8 buổi'), **TRAINING)),
    ('W12', 'Danh mục', 'Y', 'Không chọn danh mục', dict(NO_CATEGORY)),
    ('W13', 'Sản phẩm', 'Y', 'Gọi là giải pháp', text('Giải pháp phần mềm quản lý tồn kho đa chi nhánh', 'Web và app')),
    ('W14', 'Sản phẩm', 'N', 'Kệ sắt kho', dict(**text('Kệ sắt để hàng trong kho', 'Tải 500 kg/tầng'), **MACHINE)),
    ('W15', 'Sản phẩm', 'N', 'Dịch vụ kiểm kê kho', dict(**text('Dịch vụ kiểm kê kho định kỳ', 'Kiểm kê cuối quý'), **ACCOUNTING)),
    ('W16', 'Sản phẩm', 'P', 'Phần mềm ERP tổng thể', text('Phần mềm ERP tổng thể', 'Kế toán, kho, bán hàng')),
    ('W17', 'Giá', 'Y', 'Giá cao hơn ngân sách', dict(price=3500000)),
    ('W18', 'Sản phẩm', 'N', 'Máy in tem mã vạch', dict(**text('Máy in tem nhãn mã vạch', 'Khổ in 108 mm'), **IT_HARDWARE)),
    ('W19', 'Sản phẩm', 'Y', 'Ứng dụng điện thoại', text('Ứng dụng quản lý kho trên điện thoại', 'Quét mã vạch bằng camera')),
])
WMS_GOALS = [('W01', 'W17', 'Trong ngân sách xếp trên vượt ngân sách')]

# 10. BUY: ST25 rice -------------------------------------------------------------------------------------------------
RICE_BUY = dict(direction='BUY', **text('Cần mua gạo ST25 đóng túi 5 kg', 'Gạo ST25 vụ mới, túi 5 kg',
    'Siêu thị mini cần nhập gạo ST25 bán lẻ, giao tại Quận 12.'), **RICE,
    qty=2000, unit='kg', price=32000, **TERM, location='Quận 12, TP. Hồ Chí Minh')
RICE_OFFER = dict(direction='SELL', **text('Gạo ST25 túi 5 kg', 'Gạo ST25 Sóc Trăng vụ mới, túi 5 kg',
    'Nhà máy xay xát cung cấp gạo ST25 chính gốc Sóc Trăng.'), **RICE,
    qty=20000, unit='kg', price=30000, **TERM, location='TP. Sóc Trăng, Sóc Trăng')
RICE_CANDIDATES = variants(RICE_OFFER, [
    ('G01', 'Sản phẩm', 'Y', 'Trùng khớp (đối chứng)', {}),
    ('G02', 'Sản phẩm', 'Y', 'Cách viết khác', text('Gạo thơm ST25 Sóc Trăng', 'Vụ mới')),
    ('G03', 'Sản phẩm', 'Y', 'Bài bán viết tiếng Anh', text('ST25 fragrant rice 5kg bag', 'New crop, Soc Trang')),
    ('G04', 'Sản phẩm', 'Y', 'Viết không dấu', text('Gao ST25 tui 5kg', 'Vu moi')),
    ('G05', 'Sản phẩm', 'P', 'Giống gạo khác (ST24)', text('Gạo ST24 túi 5 kg', 'Vụ mới')),
    ('G06', 'Sản phẩm', 'N', 'Gạo tấm', text('Gạo tấm thơm', 'Bao 25 kg')),
    ('G07', 'Sản phẩm', 'N', 'Gạo nếp', text('Gạo nếp cái hoa vàng', 'Túi 2 kg')),
    ('G08', 'Sản phẩm', 'N', 'Bún gạo khô', text('Bún gạo khô', 'Gói 500 g')),
    ('G09', 'Sản phẩm', 'N', 'Máy xay xát', dict(**text('Máy xay xát lúa gạo', '1 tấn/giờ'), **FOOD_EQUIPMENT)),
    ('G10', 'Sản phẩm', 'N', 'Bao PP đựng gạo', dict(**text('Bao PP dệt đựng gạo 25 kg', 'In 2 màu'), **PLASTIC_PACK)),
    ('G11', 'Sản phẩm', 'P', 'Lúa tươi chưa xay', text('Lúa ST25 tươi tại ruộng', 'Thu hoạch tháng 1')),
    ('G12', 'Danh mục', 'Y', 'Không chọn danh mục', dict(NO_CATEGORY)),
    ('G13', 'Sản phẩm', 'P', 'Bao 25 kg (khác quy cách đóng gói)', text('Gạo ST25 bao 25 kg', 'Vụ mới')),
    ('G14', 'Sản phẩm', 'N', 'Bột gạo', text('Bột gạo xay', 'Gói 1 kg')),
    ('G15', 'Sản phẩm', 'N', 'Nước mắm (cùng nhóm)', dict(**text('Nước mắm Phú Quốc', 'Chai 500 ml'), **SAUCE)),
    ('G16', 'Sản phẩm', 'Y', 'Có tên thương hiệu', text('Gạo ST25 chính hãng Ông Cua', 'Túi 5 kg')),
    ('G17', 'Số lượng', 'Y', 'Chỉ có 500 kg', dict(qty=500)),
    ('G18', 'Sản phẩm', 'N', 'Vận chuyển gạo (khác ngành)', dict(**text('Dịch vụ vận chuyển gạo đi miền Bắc', 'Xe 15 tấn'), **TRANSPORT)),
    ('G19', 'Sản phẩm', 'Y', 'Gạo hữu cơ', text('Gạo ST25 hữu cơ túi 5kg', 'Chứng nhận hữu cơ')),
])
RICE_GOALS = [('G01', 'G17', 'Đủ hàng xếp trên thiếu hàng')]

# 11. BUY: 5-ply carton boxes (pieces) --------------------------------------------------------------------------------
CARTON_BUY = dict(direction='BUY', **text('Cần mua thùng carton 5 lớp', 'Kích thước 60x40x40 cm, sóng BC, in 1 màu',
    'Xưởng đồ gỗ cần thùng carton 5 lớp đóng hàng xuất khẩu.'), **CARTON,
    qty=5000, unit='cái', price=18000, **TERM, location='TP. Thủ Dầu Một, Bình Dương')
CARTON_OFFER = dict(direction='SELL', **text('Thùng carton 5 lớp sóng BC', 'Sản xuất theo kích thước, in flexo 1-4 màu',
    'Nhà máy bao bì nhận sản xuất thùng carton 3 lớp, 5 lớp theo yêu cầu.'), **CARTON,
    qty=50000, unit='cái', price=16000, **TERM, location='TP. Thuận An, Bình Dương')
CARTON_CANDIDATES = variants(CARTON_OFFER, [
    ('K01', 'Sản phẩm', 'Y', 'Trùng khớp (đối chứng)', {}),
    ('K02', 'Sản phẩm', 'Y', 'Cách viết khác', text('Sản xuất thùng giấy carton 5 lớp theo yêu cầu', 'In 1-4 màu')),
    ('K03', 'Sản phẩm', 'Y', 'Bài bán viết tiếng Anh', text('5-ply corrugated carton boxes', 'Custom sizes, flexo printing')),
    ('K04', 'Sản phẩm', 'Y', 'Viết không dấu', text('Thung carton 5 lop in theo yeu cau', 'Song BC')),
    ('K05', 'Sản phẩm', 'P', 'Thùng 3 lớp', text('Thùng carton 3 lớp', 'Sóng B')),
    ('K06', 'Sản phẩm', 'N', 'Giấy kraft cuộn (nguyên liệu)', dict(**text('Giấy kraft cuộn 150gsm', 'Khổ 1,4 m'), **PAPER)),
    ('K07', 'Sản phẩm', 'N', 'Túi giấy kraft', dict(**text('Túi giấy kraft quai xoắn', 'In logo'), **PAPER)),
    ('K08', 'Sản phẩm', 'N', 'Băng keo dán thùng', dict(**text('Băng keo dán thùng trong', 'Cuộn 100 yard'), **PLASTIC_PACK)),
    ('K09', 'Sản phẩm', 'N', 'Máy dán thùng', dict(**text('Máy dán thùng carton tự động', 'Tốc độ 20 m/phút'), **MACHINE)),
    ('K10', 'Sản phẩm', 'N', 'Pallet gỗ', text('Pallet gỗ xuất khẩu', '1200x1000 mm, hun trùng')),
    ('K11', 'Sản phẩm', 'N', 'Màng PE quấn pallet', dict(**text('Màng PE quấn pallet', 'Cuộn 17 micron'), **PLASTIC_PACK)),
    ('K12', 'Danh mục', 'Y', 'Không chọn danh mục', dict(NO_CATEGORY)),
    ('K13', 'Danh mục', 'Y', 'Chọn danh mục lân cận (Bao bì giấy)', dict(**text('Thùng carton 5 lớp in logo', 'Sóng BC'), **PAPER)),
    ('K14', 'Sản phẩm', 'N', 'Hộp giấy cứng đựng quà', text('Hộp giấy cứng cao cấp đựng quà', 'Bồi giấy mỹ thuật')),
    ('K15', 'Sản phẩm', 'P', 'Tấm carton lót (không phải thùng)', text('Tấm carton lót 5 lớp', 'Khổ 1x1,2 m')),
    ('K16', 'Sản phẩm', 'N', 'Phế liệu carton', text('Thu mua giấy carton phế liệu', 'Thùng cũ')),
    ('K17', 'Giá', 'Y', 'Giá cao hơn ngân sách', dict(price=22000)),
    ('K18', 'Sản phẩm', 'N', 'In offset catalogue', dict(**text('Dịch vụ in offset catalogue', '24 trang khổ A4'), **PRINTING)),
    ('K19', 'Sản phẩm', 'Y', 'Gọi là hộp carton', text('Hộp carton 5 lớp đóng hàng xuất khẩu', 'Theo kích thước')),
])
CARTON_GOALS = [('K01', 'K17', 'Trong ngân sách xếp trên vượt ngân sách')]

SUBJECTS = [
    dict(key='coffee-buy', name='MUA cà phê Robusta rang mộc', post=COFFEE_BUY, candidates=COFFEE_CANDIDATES, order_goals=COFFEE_GOALS),
    dict(key='steel-sell', name='BÁN thép cuộn cán nóng', post=STEEL_SELL, candidates=STEEL_CANDIDATES, order_goals=STEEL_GOALS),
    dict(key='cable-buy', name='MUA cáp điện CVV 3x2,5', post=CABLE_BUY, candidates=CABLE_CANDIDATES, order_goals=CABLE_GOALS),
    dict(key='truck-buy', name='MUA vận chuyển container', post=TRUCK_BUY, candidates=TRUCK_CANDIDATES, order_goals=TRUCK_GOALS),
    dict(key='fabric-sell', name='BÁN vải cotton 100%', post=FABRIC_SELL, candidates=FABRIC_CANDIDATES, order_goals=FABRIC_GOALS),
    dict(key='wms-buy', name='MUA phần mềm quản lý kho', post=WMS_BUY, candidates=WMS_CANDIDATES, order_goals=WMS_GOALS),
    dict(key='rice-buy', name='MUA gạo ST25 túi 5 kg', post=RICE_BUY, candidates=RICE_CANDIDATES, order_goals=RICE_GOALS),
    dict(key='carton-buy', name='MUA thùng carton 5 lớp', post=CARTON_BUY, candidates=CARTON_CANDIDATES, order_goals=CARTON_GOALS),
]
