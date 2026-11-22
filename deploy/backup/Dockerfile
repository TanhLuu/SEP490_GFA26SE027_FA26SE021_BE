ARG POSTGRES_IMAGE=postgres:18-bookworm
FROM ${POSTGRES_IMAGE}
ENV TZ=UTC
RUN apt-get update && apt-get install -y --no-install-recommends python3 cron ca-certificates \
    && rm -rf /var/lib/apt/lists/*
COPY backup.py /opt/backup/backup.py
COPY entrypoint.py /opt/backup/entrypoint.py
ENTRYPOINT ["python3", "/opt/backup/entrypoint.py"]
