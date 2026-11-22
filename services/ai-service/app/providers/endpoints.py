def openai_endpoint(base_url: str, resource: str) -> str:
    """Accept an API root or its /v1 prefix without duplicating the version."""
    root = base_url.rstrip("/")
    return root + ("/" if root.endswith("/v1") else "/v1/") + resource
