FROM python:3.12-slim
ENV PYTHONDONTWRITEBYTECODE=1 PYTHONUNBUFFERED=1 AI_ENVIRONMENT=Production
WORKDIR /app
RUN useradd --create-home --uid 1654 app
COPY pyproject.toml ./
COPY app ./app
COPY alembic.ini ./
RUN python -m venv /opt/venv && /opt/venv/bin/python -m pip install --no-cache-dir .
ENV PATH="/opt/venv/bin:$PATH"
USER app
EXPOSE 8080
CMD ["uvicorn", "app.main:create_app", "--factory", "--host", "0.0.0.0", "--port", "8080", "--no-access-log", "--no-server-header"]
