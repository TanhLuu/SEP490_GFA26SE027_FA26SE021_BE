import json
import logging


class SafeFormatter(logging.Formatter):
    def __init__(self, environment: str):
        super().__init__()
        self.environment = environment

    def format(self, record: logging.LogRecord) -> str:
        # Only controlled event names are emitted by this service. Never append
        # exception details, URLs, environment dumps or arbitrary request data.
        return json.dumps({
            "service": "ai-service", "environment": self.environment,
            "level": record.levelname, "event": record.getMessage(),
        })


def configure_logging(environment: str, level: str) -> logging.Logger:
    logger = logging.getLogger("bizconnect.ai")
    handler = logging.StreamHandler()
    handler.setFormatter(SafeFormatter(environment))
    logger.handlers = [handler]
    logger.setLevel(level)
    logger.propagate = False
    return logger
