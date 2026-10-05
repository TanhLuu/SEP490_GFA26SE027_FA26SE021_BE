from dataclasses import dataclass, field


class DocumentError(Exception):
    def __init__(self, code: str, status: int = 422):
        self.code, self.status = code, status
        super().__init__(code)  # Never retain parser detail/paths/content.


@dataclass(frozen=True)
class ExtractedDocument:
    detected_file_type: str
    original_filename: str
    text: str = field(repr=False)
    extracted_character_count: int
    page_count: int | None = None
