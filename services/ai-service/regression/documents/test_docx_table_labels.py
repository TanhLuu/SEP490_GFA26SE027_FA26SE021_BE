import pytest
from docx import Document

from app.core.config import Settings
from app.documents.service import extract_document
from tests.documents.files import docx_bytes


def extract(rows):
    doc = Document()
    table = doc.add_table(rows=0, cols=len(rows[0]))
    for row in rows:
        for cell, value in zip(table.add_row().cells, row):
            cell.text = value
    return extract_document(docx_bytes(doc), 'catalog.docx', None, Settings()).text


@pytest.mark.parametrize('labels, values', [
    (('Tác phẩm', 'Xuất xứ', 'Chất liệu'), ('Mặt trời', 'Hà Nội', 'Đồng')),
    (('Học phần', 'Số tín chỉ', 'Giảng viên'), ('Âm học', '3', 'Nguyễn An')),
    (('Sample ID', 'Temperature', 'Result'), ('AC41', '25 °C', 'Stable')),
])
def test_subject_columns_stay_attached_to_values(labels, values):
    text = extract([labels, values])
    assert ' | '.join(f'{key}: {value}' for key, value in zip(labels, values)) in text


def test_a_single_label_in_a_data_row_is_not_a_header():
    text = extract([('Phương pháp', 'Hà Nội', '350'), ('Mặt trời', 'Hải Phòng', '170')])
    assert 'Cột A: Phương pháp | Cột B: Hà Nội | Cột C: 350' in text
