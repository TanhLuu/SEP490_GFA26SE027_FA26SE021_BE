"""Regenerate authoritative AI protobuf artifacts; no manual generated edits."""
from pathlib import Path
import subprocess
import sys

service = Path(__file__).resolve().parents[1]
repo = service.parents[1]
output = Path(sys.argv[1]) if len(sys.argv) > 1 else service
output.mkdir(parents=True, exist_ok=True)
subprocess.run([sys.executable, "-m", "grpc_tools.protoc",
    f"-Iapp/grpc_gen={repo / 'contracts/grpc/ai/v1'}",
    f"--python_out={output}", f"--grpc_python_out={output}",
    "app/grpc_gen/ai_service.proto"], check=True)
