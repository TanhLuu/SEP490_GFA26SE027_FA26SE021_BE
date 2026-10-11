import sys
import traceback
import uvicorn

if __name__ == "__main__":
    try:
        uvicorn.run(
            "app.main:create_app",
            factory=True,
            host="127.0.0.1",
            port=5901,
            access_log=False,
            server_header=False,
        )
    except SystemExit:
        pass
    except Exception as e:
        traceback.print_exc()
        sys.exit(1)

