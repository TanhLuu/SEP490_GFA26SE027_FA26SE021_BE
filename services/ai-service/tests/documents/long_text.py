def long_text(facts,sections=80):
    noise=('Bộ phận văn thư tổ chức lưu trữ biên bản và kiểm tra danh mục hồ sơ định kỳ. '
        'Nhân sự cập nhật sổ theo dõi và chuyển thông tin đến đơn vị phụ trách. '
        'Công tác tổ chức bảo đảm sự phối hợp giữa các đơn vị theo quy trình đã ban hành.')
    return '\n\n'.join(f'Điều {i}. Quy trình vận hành\n'+facts.get(i,noise)
        for i in range(1,sections+1))
