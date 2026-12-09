"""Vietnamese output guard, including quoted prose and source labels."""
from app.features.execution.output_validation import reject_output
from app.core.vietnamese_policy import is_vietnamese_prose


def validate_preferred_language(text,language,evidence,failure_code):
    if not is_vietnamese_prose(text):
        reject_output(failure_code,'ANSWER_LANGUAGE_PREFERENCE')
    return text
