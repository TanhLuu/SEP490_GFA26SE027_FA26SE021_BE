import pytest
from docx import Document
from docx.oxml import parse_xml
from docx.oxml.ns import nsdecls

from app.core.config import Settings
from app.documents.models import DocumentError
from app.documents.service import extract_document
from tests.documents.files import docx_bytes


def extract(document):
    return extract_document(docx_bytes(document), 'lecture.docx', None, Settings()).text


def math_run(value):
    return f'<m:r><m:t>{value}</m:t></m:r>'


def add_equation(paragraph, expression):
    paragraph._p.append(parse_xml(f'<m:oMath {nsdecls("m")}>{expression}</m:oMath>'))


def test_fraction_keeps_grouped_denominator_in_a_table():
    doc = Document()
    cell = doc.add_table(rows=1, cols=1).cell(0, 0)
    add_equation(cell.paragraphs[0], math_run('p = ') +
                 f'<m:f><m:num>{math_run("a")}</m:num><m:den>{math_run("b+c")}</m:den></m:f>')
    assert 'p = (a / (b+c))' in extract(doc)


@pytest.mark.parametrize(('tag', 'child', 'symbol'), [('sSup', 'sup', '^'), ('sSub', 'sub', '_')])
def test_script_preserves_its_position(tag, child, symbol):
    doc = Document()
    add_equation(doc.add_paragraph(), f'<m:{tag}><m:e>{math_run("a")}</m:e>'
                 f'<m:{child}>{math_run("2")}</m:{child}></m:{tag}>')
    assert extract(doc) == f'a{symbol}2'


def test_formatted_number_is_not_joined_to_the_base():
    doc = Document()
    p = doc.add_paragraph('10')
    p.add_run('3').font.superscript = True
    assert extract(doc) == '10^3'


def test_missing_denominator_rejects_the_document():
    doc = Document()
    add_equation(doc.add_paragraph('Kết quả '), f'<m:f><m:num>{math_run("1")}</m:num></m:f>')
    with pytest.raises(DocumentError, match='AI_DOCUMENT_UNSUPPORTED_STRUCTURE'):
        extract(doc)


@pytest.mark.parametrize('symbol', ['∑', '∏', '∫'])
def test_operator_keeps_limits_and_operand(symbol):
    from app.core.vietnamese_policy import equations

    doc = Document()
    add_equation(doc.add_paragraph(), f'<m:nary><m:naryPr><m:chr m:val="{symbol}"/></m:naryPr>'
                 f'<m:sub>{math_run("1")}</m:sub><m:sup>{math_run("4")}</m:sup>'
                 f'<m:e>{math_run("x")}</m:e></m:nary>')
    value = extract(doc)
    assert value == f'{symbol}_(1)^(4) x'
    assert equations(value) - equations(value.replace('4', '5'))


def test_matrix_preserves_rows_and_rejects_missing_cells():
    from app.core.vietnamese_policy import equations

    def matrix(rows):
        doc = Document()
        data = ''.join('<m:mr>' + ''.join(f'<m:e>{math_run(c)}</m:e>' for c in row)
                       + '</m:mr>' for row in rows)
        add_equation(doc.add_paragraph(), f'<m:m>{data}</m:m>')
        return extract(doc)

    value = matrix(['12', '34'])
    assert value == '[[1, 2], [3, 4]]'
    assert equations(value) - equations(matrix(['13', '24']))
    with pytest.raises(DocumentError, match='AI_DOCUMENT_UNSUPPORTED_STRUCTURE'):
        matrix(['12', '3'])


def test_unknown_matrix_cannot_be_silently_removed():
    doc = Document()
    add_equation(doc.add_paragraph('Kết quả '), '<m:m><m:mr/></m:m>')
    with pytest.raises(DocumentError, match='AI_DOCUMENT_UNSUPPORTED_STRUCTURE'):
        extract(doc)
