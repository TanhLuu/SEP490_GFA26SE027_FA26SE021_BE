FROM node:22-bookworm-slim AS word-reader
WORKDIR /word-reader
COPY app/documents/doc_reader/package*.json ./
RUN npm ci --omit=dev --ignore-scripts

FROM python:3.12-slim
ENV PYTHONDONTWRITEBYTECODE=1 PYTHONUNBUFFERED=1 AI_ENVIRONMENT=Production
WORKDIR /app
RUN apt-get update && apt-get install -y --no-install-recommends libstdc++6 && rm -rf /var/lib/apt/lists/*
RUN useradd --create-home --uid 1654 app
COPY pyproject.toml ./
COPY app ./app
COPY --from=word-reader /usr/local/bin/node /usr/local/bin/node
COPY --from=word-reader /word-reader/node_modules ./app/documents/doc_reader/node_modules
COPY alembic.ini ./
RUN python -m venv /opt/venv && /opt/venv/bin/python -m pip install --no-cache-dir .
ENV PATH="/opt/venv/bin:$PATH"
USER app
EXPOSE 8080
CMD ["uvicorn", "app.main:create_app", "--factory", "--host", "0.0.0.0", "--port", "8080", "--no-access-log", "--no-server-header"]
