# AI Service test suites

Run from the service directory.

- `python -m pytest tests -m "not integration"` runs the command and query handler unit suite.
- `python -m pytest regression` runs additional technical regression checks, including unit-level examples for document parsing, grounding, classification, matching and provider behavior.
- `python -m pytest tests/integration -m integration` exercises service integration.
- `python -m pytest tests regression -m "not integration"` runs both non-integration suites.

CI runs all three suites separately. Keep shared document builders in tests/documents because integration tests also use them.
