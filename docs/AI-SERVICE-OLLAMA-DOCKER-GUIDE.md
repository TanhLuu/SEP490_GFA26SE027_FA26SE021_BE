# AI Service với Ollama Docker — sau Phase 8

## Trạng thái và giới hạn

**LOCAL OLLAMA PROVIDER: VERIFIED IN DEVELOPMENT DOCKER ENVIRONMENT.**
Context `desktop-linux`, container `ollama`, image `ollama/ollama:latest`,
host11434 → container11434. Model cài sẵn `qwen2.5:3b`, ID `357c53fb659c`.
Direct POST `/v1/chat/completions` trả `OLLAMA_OK`. Shared network đã kiểm chứng:
`bizconnect-local`; AI gọi `http://ollama:11434`, giữ nguyên bridge cũ của Ollama.

DB AI Development riêng: `bizconnect-ai-ollama-dev-db`, image `postgres:18`, volume
cùng tên, `ai_db`/`ai_user` (NOSUPERUSER/NOCREATEDB/NOCREATEROLE). PostgreSQL có sẵn
`postgres-pgvector` chỉ inspect, không sửa dữ liệu. AI/Ollama/DB AI cùng network.
AI image `bizconnect-ai:admin-token-dev`, container `bizconnect-ai-ollama-dev`,
URL `http://127.0.0.1:58080`, Swagger `http://127.0.0.1:58080/swagger`.
Port58080 chỉ Development; canonical host port vẫn **UNRESOLVED**.
Fallback `host.docker.internal` không cần dùng và chưa được kiểm chứng.

Transport HTTPX `OPENAI_COMPATIBLE` được giữ nguyên. Ollama hỗ trợ
[`/v1/chat/completions`](https://docs.ollama.com/api/openai-compatibility);
không cài Ollama/OpenAI SDK. LOCAL HTTP được phép, REMOTE vẫn yêu cầu HTTPS.
Không credential => không thêm Authorization cho provider; service JWT không
được chuyển tiếp. AI chỉ quyết định hỗ trợ, không thay đổi quyền hay domain truth.

Internet AI provider **NOT VERIFIED**; IAM service-token issuance/provisioning
**NOT IMPLEMENTED / NOT VERIFIED IN INSPECTED IAM**; RabbitMQ **DEFERRED**.
Token bên dưới **NOT A REAL IAM TOKEN**, chỉ để Development. Kết nối thành công
không chứng minh chất lượng model, factual accuracy hay khả năng Production.

## HOW TO RUN AI SERVICE WITH YOUR OLLAMA DOCKER

Dùng PowerShell từ repository root. Cần Docker Desktop Linux containers,
Ollama container có model chat/instruct cục bộ, và `ai_db`/`ai_user` đã được cấp
riêng. Không dùng model cloud hoặc tự tải model lớn. Không chạy downgrade/reset
database. Quy trình không yêu cầu viết SQL bằng tay.

### 1. Xác định container và các giá trị dùng chung

```powershell
Set-Location E:\Project\SEP490\SEP490_GFA26SE027_FA26SE021_BE
$ErrorActionPreference = 'Stop'
docker version
docker context ls
docker context show
docker ps -a --format '{{.Names}} {{.Image}} {{.Status}} {{.Ports}}'
$Ollama = 'ollama' # tên đã inspect; đổi nếu triển khai khác
docker inspect $Ollama --format '{{.Name}} {{.Config.Image}} {{.State.Status}} {{json .NetworkSettings.Ports}} {{json .NetworkSettings.Networks}}'
$Pg = 'bizconnect-ai-ollama-dev-db' # Development AI riêng đã provision
$Network = 'bizconnect-local' # network đã tồn tại, kết nối Ollama ở bước 4
$AiName = 'bizconnect-ai-ollama-dev' # đang chạy sau kiểm chứng; dùng lại hoặc recreate chỉ AI
$Tenant = '11111111-1111-4111-8111-111111111111'
$Service = Join-Path (Get-Location) 'services\ai-service'
$Local = Join-Path $Service '.local'
New-Item -ItemType Directory -Force $Local | Out-Null
$Run = [guid]::NewGuid().ToString('N')
```

Tenant trên chỉ là external ID thử nghiệm; AI không tạo Platform Tenant.

### 2. Chọn đúng model đã cài

```powershell
docker exec $Ollama ollama list
$Model = 'qwen2.5:3b' # đúng model ollama list đã trả về
```

Nếu chưa có model, dừng kiểm chứng E2E. Bạn có thể tự chọn model và chạy
`docker exec $Ollama ollama pull <MODEL_BẠN_CHỌN>`; lệnh tải mạng/tốn dung lượng,
**không được tự thực thi bởi Codex**. Trong môi trường đã kiểm chứng model trên
có sẵn, không cần pull.

### 3. Kiểm tra Ollama trực tiếp, không gửi JWT

Lệnh trực tiếp từ Windows đã chạy thật, không cần SDK hay Authorization:

```powershell
$Body = @{model=$Model;messages=@(@{role='user';content='Reply with exactly: OLLAMA_OK'});stream=$false} | ConvertTo-Json -Depth 6
$Direct = Invoke-RestMethod -Method Post -Uri 'http://localhost:11434/v1/chat/completions' -ContentType 'application/json' -Body $Body -TimeoutSec 120
$Direct.choices[0].message.content
if (-not $Direct.choices[0].message.content) { throw 'Incompatible response' }
```

Phải có content hợp lệ; mong đợi `OLLAMA_OK`. Nếu model không tuân thủ yêu cầu,
đánh giá riêng, không coi transport thành công là chứng minh chất lượng.

### 4. Chuẩn bị shared Docker network và PostgreSQL

```powershell
docker network ls
docker inspect $Pg --format '{{.Name}} {{.State.Status}} {{json .NetworkSettings.Networks}}'
function Connect-LocalNetwork($Name) {
    $Networks = docker inspect $Name --format '{{json .NetworkSettings.Networks}}' | ConvertFrom-Json
    if ($Networks.PSObject.Properties.Name -notcontains $Network) {
        docker network connect $Network $Name
        if ($LASTEXITCODE -ne 0) { throw "Cannot connect $Name" }
    }
}
Connect-LocalNetwork $Ollama
Connect-LocalNetwork $Pg
$OllamaUrl = "http://$($Ollama):11434"
```

Không disconnect network cũ. Đã connected thì không cần connect lại. AI dùng
Docker DNS của container; 11434 là port nội bộ Ollama, 5432 của PostgreSQL.
Không sửa Compose/gateway. Nếu container nghe port khác, phải kiểm tra lại.

### 5. Tạo RSA/token Development ngoài AI runtime

```powershell
# Build trước token tool để dùng dependencies sẵn có, không cài lại mỗi lần.
# Lần kiểm chứng conversation dùng Docker Desktop builder mặc định.
docker build -t bizconnect-ai:admin-token-dev services/ai-service
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
function New-DevToken {
    docker run --rm --user 0 --env AI_ENVIRONMENT=Development --mount "type=bind,source=$Service,target=/workspace" -w /workspace bizconnect-ai:admin-token-dev python scripts/dev_generate_service_jwt.py
    if ($LASTEXITCODE -ne 0) { throw 'Cannot generate local development token' }
}
New-DevToken
$Public = Join-Path $Local 'iam\public.pem'
$TokenFile = Join-Path $Local 'iam\service.jwt'
```

Artifacts `.local/iam/private.pem`, `public.pem`, `service.jwt` bị Git/Docker
ignore. Tool tạo RSA 2048, RS256, `sub=service=ollama-api-test-client`, kid
`ollama-dev-key`, issuer `https://localhost:5100`, audience `bizconnect.local`,
`nbf=iat`, random UUID jti, không sid/sst. Token sống 300 giây. Tool tái sử dụng
key hợp lệ; `New-DevToken` cấp token mới, không cần restart AI. Không in key/token.
Nếu tự rotate key, phải cập nhật public trust rồi recreate AI container.
Private key không mount vào AI. Tool riêng không phải IAM issuer Production.
`--user 0` chỉ cho container tooling ngắn hạn đọc test key; runtime vẫn app/1654.

### 6. Build image và cấu hình/migrate/bootstrap

```powershell
docker build -t bizconnect-ai:admin-token-dev services/ai-service
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
$EnvFile = Join-Path $Local 'ollama-dev.env'
if (-not (Test-Path $EnvFile)) {
  $DbSecret = Read-Host 'Mật khẩu ai_user đã được cấp cho ai_db' -AsSecureString
  $DbPlain = [System.Net.NetworkCredential]::new('', $DbSecret).Password
  $DbEncoded = [uri]::EscapeDataString($DbPlain)
$Trust = '[' + (@{kid='ollama-dev-key';public_key_path='/keys/public.pem'} | ConvertTo-Json -Compress) + ']'
@(
  'AI_ENVIRONMENT=Development', 'AI_LOG_LEVEL=INFO',
  "ConnectionStrings__DefaultConnection=postgresql+asyncpg://ai_user:$($DbEncoded)@$($Pg):5432/ai_db",
  'DevelopmentSeed__Enabled=true', 'AI_DEV_OLLAMA_ENABLED=true',
  "AI_DEV_OLLAMA_BASE_URL=$OllamaUrl", "AI_DEV_OLLAMA_MODEL=$Model",
  "AI_DEV_OLLAMA_TENANT_ID=$Tenant", 'AI_PROVIDER_TIMEOUT_SECONDS=120',
  'AI_IAM_ISSUER=https://localhost:5100', 'AI_IAM_AUDIENCE=bizconnect.local',
  'AI_ALLOWED_SERVICE_SUBJECTS=ollama-api-test-client', "AI_IAM_TRUSTED_KEYS_JSON=$Trust"
) | Set-Content -Encoding ascii $EnvFile
Remove-Variable DbPlain, DbEncoded
}
# File đã tạo trong lượt kiểm chứng: giữ nguyên secret, không in nội dung.
docker run --rm --network $Network --env-file $EnvFile bizconnect-ai:admin-token-dev python -m alembic upgrade head
if ($LASTEXITCODE -ne 0) { throw 'Migration failed; verify AI-only DB/role/config' }
docker run --rm --network $Network --env-file $EnvFile bizconnect-ai:admin-token-dev python -m alembic check
if ($LASTEXITCODE -ne 0) { throw 'Schema drift' }
docker run --rm --network $Network --env-file $EnvFile bizconnect-ai:admin-token-dev python -m app.db.seed
if ($LASTEXITCODE -ne 0) { throw 'Bootstrap failed; do not overwrite conflicting rows' }
```

Không in/chia sẻ env file; bảo vệ bằng quyền user Windows, xóa khi kết thúc.
Nếu `ai_db`/`ai_user` chưa được cấp, dừng và nhờ người sở hữu PostgreSQL provision
riêng; không dùng admin làm application user. Upgrade không downgrade/xóa data.

Bootstrap tắt mặc định; chỉ Development + seed enabled + Ollama enabled mới tạo
provider `ollama-local` LOCAL/OPENAI_COMPATIBLE, model `ollama-local-chat` CHAT
enabled và tenant defaults. Không secret reference. Fixed provider/model UUID,
tenant row UUID deterministic; row trùng natural key nhưng ownership khác =>
rollback rõ ràng. Chỉ cập nhật URL/model/enabled của row do bootstrap sở hữu;
không sửa display name/budget khác. Không có migration mới hay model auto-discovery.

### 7. Chạy AI: chỉ public key, user app/UID1654, port8080

```powershell
# Nếu AI này đang chạy sau kiểm chứng, dùng luôn. Nếu đã xóa, recreate:
if (-not (docker ps -a --filter "name=^/$AiName$" --format '{{.Names}}')) {
    docker run -d --name $AiName --network $Network -p '127.0.0.1:58080:8080' --env-file $EnvFile --mount "type=bind,source=$Public,target=/keys/public.pem,readonly" bizconnect-ai:admin-token-dev
    if ($LASTEXITCODE -ne 0) { throw 'AI startup failed' }
} else { docker start $AiName | Out-Null }
$HostPort = ((docker port $AiName 8080/tcp).Trim() -split ':')[-1]
$AiUrl = "http://127.0.0.1:$HostPort"
```

Ollama không nằm trong image AI; không mount cả `.local/iam` vì chứa private key.
Startup không tự migrate, nên bước 6 phải hoàn tất trước. Không có auth bypass.

### 8–10. Health, Swagger và headers

```powershell
Invoke-RestMethod "$AiUrl/health"
Invoke-RestMethod "$AiUrl/health/ready"
Invoke-RestMethod "$AiUrl/api/system/info"
Start-Process "$AiUrl/swagger"
New-DevToken # refresh sau thời gian build/setup
$Token = (Get-Content $TokenFile -Raw).Trim()
function Invoke-Ai($Method, $Path, $Body, $Step) {
    $Headers = @{Authorization="Bearer $((Get-Content $TokenFile -Raw).Trim())";'X-Correlation-Id'="ollama-$Run-$Step";'Idempotency-Key'="ollama-$Run-$Step"}
    Invoke-RestMethod -Method $Method -Uri "$AiUrl/internal/ai/$Path" -Headers $Headers -ContentType 'application/json' -Body ($Body | ConvertTo-Json -Depth 10) -TimeoutSec 125
}
```

Health/ready: 200 khi DB sẵn sàng; system info chỉ service/version/environment.
Development OpenAPI `/swagger/v1/swagger.json`: 20 paths/21 operations;
Production docs 404. Swagger không miễn JWT. Không nhập token vào website khác.

### 11. Ingest context

```powershell
$Context = Invoke-Ai PUT 'context/documents' @{
  tenant_id=$Tenant; source_type='COMPANY'; external_source_id='dev-company-a';
  external_document_id='dev-profile-a'; source_version='v1'; title='Development ERP profile';
  content='BizConnect member profile indicates expertise in ERP integration, API development and cloud deployment.'
} 'context'
$Context
```

### 12. Ingest hai COMPANY candidates

```powershell
Invoke-Ai PUT 'match-candidates' @{tenant_id=$Tenant;external_candidate_id='dev-company-a';source_version='v1';display_name='ERP Software';profile_text='Software company specializing in ERP integration, cloud migration, APIs and enterprise systems.'} 'candidate-a'
Invoke-Ai PUT 'match-candidates' @{tenant_id=$Tenant;external_candidate_id='dev-company-b';source_version='v1';display_name='Farm Logistics';profile_text='Company specializing in agricultural equipment and logistics.'} 'candidate-b'
```

Route tự chọn candidate_type COMPANY; không gửi provider/model/URL/token vào body.

### 13. Recommend và lấy IDs thật

```powershell
$Query = 'ERP integration cloud'
$Recommendation = Invoke-Ai POST 'recommendations' @{tenant_id=$Tenant;subject_type='NEED';external_subject_id="dev-need-$Run";subject_version='v1';query_text=$Query;top_k=2} 'recommend'
$Recommendation
$Best = $Recommendation.recommendations | Sort-Object rank | Select-Object -First 1
if (-not $Best) { throw 'No lexical candidate; check tenant/query/active projections' }
$RunId = $Recommendation.recommendation_run_id
$ResultId = $Best.recommendation_result_id
```

Candidate A khớp lexical tốt hơn B; candidate không khớp có thể bị loại.
PostgreSQL `simple` + `plainto_tsquery` yêu cầu đủ các từ; dùng từ khóa ngắn
trong query, không dùng nguyên câu có các từ không tồn tại trong profile.
Endpoint này **0 model/provider calls**. Score không phải confidence hay quality.

### 14. Explain bằng Ollama

```powershell
New-DevToken
$Explanation = Invoke-Ai POST 'recommendations/explain' @{tenant_id=$Tenant;recommendation_run_id=$RunId;recommendation_result_id=$ResultId;subject_text=$Query} 'explain'
$Explanation
```

Phải dùng đúng query đã recommend. Thành công: HTTP200, explanation_id,
execution_id và explanation_text (DTO này không có field status);
derived output lưu theo policy, không đổi rank/score.

### 15. Grounded assistant bằng Ollama

```powershell
$Answer = Invoke-Ai POST 'assistant/answer' @{tenant_id=$Tenant;user_message='Based only on the available context, what technical capabilities does this company have?';retrieval_query='ERP integration API cloud';top_k=5;source_types=@('COMPANY')} 'assistant'
$Answer
```

Thành công: SUCCEEDED, content và retrieved_chunk_count >0. Không conversation_id: content transient;
replay cùng key trả metadata/content null, không gọi lại model.

### 16. Engagement bằng Ollama

```powershell
New-DevToken
$Analysis = Invoke-Ai POST 'engagement/analyze' @{tenant_id=$Tenant;subject_type='NEED';external_subject_id="dev-need-$Run";subject_version='v1';interaction_summary='The business asked for an ERP integration proposal, discussed cloud deployment and requested a follow-up meeting.';retrieval_query='ERP integration API cloud';top_k=5;source_types=@('COMPANY')} 'engagement'
$Analysis
```

Thành công: HTTP200, analysis_id, execution_id, engagement_level
LOW/MEDIUM/HIGH/UNKNOWN và bounded rationale_text (DTO này không có field status).
Extra JSON field, Markdown hay invalid JSON từ model bị từ chối, không nới validator.
Prompt v1 giữ nguyên; chưa có bằng chứng cần đổi prompt version.

Explain/assistant/engagement gọi model; idempotency replay không gọi lại.
Key cũ với input khác =>409. Dùng `$Run` mới cho workflow mới; không retry durable.

### 17. Logs an toàn, optional deactivation và lỗi

```powershell
docker logs --tail 60 $AiName
# Tùy chọn, sau khi test xong; deactivation giữ lịch sử:
# Invoke-Ai POST 'context/sources/deactivate' @{tenant_id=$Tenant;source_type='COMPANY';external_source_id='dev-company-a'} 'deactivate-context'
# Invoke-Ai POST 'match-candidates/deactivate' @{tenant_id=$Tenant;external_candidate_id='dev-company-a'} 'deactivate-candidate'
```

Không in JWT, env dump, private key, connection string hay toàn bộ payload.
Liveness không phụ thuộc Ollama; readiness chỉ PostgreSQL. Đã kiểm chứng stop/start
Ollama thật: 503 AI_PROVIDER_UNAVAILABLE, health/ready200, rồi assistant SUCCEEDED.
Lệnh tái kiểm tra dưới đây dừng tạm thời Ollama; chỉ chạy khi không có job khác.

```powershell
New-DevToken
try {
    docker stop $Ollama
    try {
        Invoke-Ai POST 'assistant/answer' @{tenant_id=$Tenant;user_message='What technical capabilities are evidenced?';retrieval_query='ERP integration API cloud';source_types=@('COMPANY')} "outage-$([guid]::NewGuid().ToString('N'))"
        throw 'Expected provider failure missing'
    } catch [System.Net.WebException] {
        if ([int]$_.Exception.Response.StatusCode -ne 503) { throw }
        'Expected HTTP503 AI_PROVIDER_UNAVAILABLE'
    }
    Invoke-RestMethod "$AiUrl/health"
    Invoke-RestMethod "$AiUrl/health/ready"
} finally { docker start $Ollama }
New-DevToken
Invoke-Ai POST 'assistant/answer' @{tenant_id=$Tenant;user_message='What technical capabilities are evidenced?';retrieval_query='ERP integration API cloud';source_types=@('COMPANY')} "recovery-$([guid]::NewGuid().ToString('N'))"
```

Catch WebException phù hợp Windows PowerShell5.1; PowerShell7 sử dụng exception
HTTP tương ứng nếu muốn xử lý status bằng script. Không lưu raw provider exception.

| Kết quả | Kiểm tra / xử lý |
| --- | --- |
| 401 | Token hết hạn/sai signer/kid/issuer/audience; chạy New-DevToken, dùng public key đúng |
| 403 | sub=service không thuộc allowlist; không dùng user JWT hay X-Role |
| 409 | Key đã dùng với input khác/in-progress; replay input cũ hoặc dùng key mới |
| 413 | Body hoặc giới hạn input vượt mức; giảm input, không tắt limit |
| 502 | Provider từ chối/model not found hoặc output sai schema; kiểm tra model chính xác |
| 503 | Provider/config/tenant/capacity unavailable; kiểm tra seed, DNS, network và trạng thái provider |
| 504 | Model quá chậm; warm model trực tiếp, chọn model đã cài phù hợp; timeout tối đa120s |
| Ollama unreachable | Container running, shared network, Docker DNS, listen11434; không đổi TLS validation |
| Model not found | ollama list, đặt đúng tên/tag; không tự download trong startup |
| Engagement invalid JSON | Chọn model phù hợp; giữ strict validator, không sửa v1 âm thầm |
| Ownership conflict | Có row chưa chứng minh ownership; không xóa/ghi đè, chọn cấu hình/test tenant an toàn |

Đổi model: chọn **đã cài** trong `ollama list`, cập nhật `AI_DEV_OLLAMA_MODEL` trong
env file, chạy lại `python -m app.db.seed` như bước6, recreate **chỉ AI container**
để cập nhật env. Bootstrap giữ cùng provider/model IDs; không rebuild/migration.
Mọi tenant trỏ model bootstrap này sẽ dùng model mới; dùng tenant test riêng.

### 18. Dừng/xóa chỉ AI test container

```powershell
docker stop $AiName
docker rm $AiName
Remove-Variable Token -ErrorAction SilentlyContinue
# Giữ env file ignored cho lần chạy lại; chỉ xóa khi đã lưu credential bên ngoài:
# Remove-Item -LiteralPath $EnvFile -ErrorAction SilentlyContinue
Remove-Item -LiteralPath $TokenFile -ErrorAction SilentlyContinue
```

Không xóa Ollama/PostgreSQL/container/volume/model hay disconnect network cũ.
Private/public test key còn trong ignored `.local/iam` để tái sử dụng; xóa riêng
hai file nếu không cần nữa, rồi tạo/cập nhật public trust ở lần chạy tiếp theo.

## Historical Ollama-only integration evidence (before document upload)

Giữ chính xác 16 pytest workflows; mở rộng seed workflow trong test hiện có.
Kiểm tra triple opt-in, Production không seed, validation model/tenant/URL,
LOCAL/no secret, idempotency/concurrency, update owned rows và rollback khi
provider/model/tenant row có ownership khác. Không thêm migration hay endpoint.
Report 5 lịch sử Phase8 không sửa. Kết quả chạy fresh được báo riêng trong task.
Controlled provider tests không chứng minh Ollama thật đã hoạt động.

Fresh post-release verification: **16 discovered / 16 passed / 0 failed / 0 skipped,
75.77s**. Dependency/import/AST PASS; PostgreSQL18.6 (`ai_user`, AI-only `ai_db`):
Historical pre-conversation result: 12 tables/143 columns/5 migrations, 13 internal RESTRICT/0 external FKs,
56 CHECK/12 UNIQUE/36 indexes/30 unique indexes. Clean/repeat upgrade PASS;
Alembic check no drift. Docker build PASS, app/UID1654/8080, Dev/Production
health/ready PASS; Dev OpenAPI11/11, Production docs404. JWT tool signature,
claims, expiry, stable-key regeneration, Production/path rejection PASS.
Runtime mounts public key only; image excludes signing script/private material.
Real `qwen2.5:3b` E2E PASS: context + hai candidates + ranking + explanation +
grounded assistant + strict engagement (`MEDIUM`). Prompt registry/v1 unchanged.
Observer chỉ giữ counters/header-presence, không lưu packets/body/token: ranking
0 calls; ba capability đúng3 calls, 0 Authorization headers, 0 forwarded inbound
service headers. Replay không thêm call; tenant khác không thấy candidates/context.
Ollama stop thật: HTTP503 `AI_PROVIDER_UNAVAILABLE`, safe message, health/ready200.
Restart cùng container/model: assistant SUCCEEDED với context. Không xóa volume/model.
Explanation của model có nhận xét lexical không chính xác; giữ nguyên rank/score
trong DB. Đây là PASS tích hợp, không phải phê duyệt chất lượng explanation.
Source secret/cross-database/TLS-bypass scan has no positive findings.

## Document Upload and Grounded RAG

Trạng thái hiện tại: TXT UTF-8/BOM, PDF có text, DOCX đoạn văn + bảng **PASS**.
Ollama thật `qwen2.5:3b` trả đúng `ORANGE-COMET-7421`, `PDF-NEBULA-3819`,
`DOCX-AURORA-5294`, `TABLE-VEGA-6382` sau upload → chunk → FTS → grounded assistant.
PDF chỉ có ảnh trả422 `AI_DOCUMENT_TEXT_NOT_FOUND`; **OCR NOT IMPLEMENTED**.
DOC/DOCM/XLS/XLSX/PPT/PPTX/HTML/images/ZIP/URL upload không hỗ trợ.

Đây là các lệnh đã kiểm chứng trên Windows PowerShell5.1. Dùng `curl.exe -F`;
`Invoke-RestMethod -Form` không có trên bản5.1. Không tự đặt Content-Type cho
multipart; curl tạo boundary. Không in `$Jwt` hoặc nội dung env/private key.
Chuẩn bị DB/network/env/public key theo bước1–6 ở trên nếu chưa có.

### 1. Build và chạy container mới

```powershell
Set-Location E:\Project\SEP490\SEP490_GFA26SE027_FA26SE021_BE
$ErrorActionPreference = 'Stop'
$Service = Join-Path (Get-Location) 'services\ai-service'
$Local = Join-Path $Service '.local'
$EnvFile = Join-Path $Local 'ollama-dev.env'
$Public = Join-Path $Local 'iam\public.pem'
$AiName = 'bizconnect-ai-ollama-dev'
$AiUrl = 'http://127.0.0.1:58080'
$Tenant = '11111111-1111-4111-8111-111111111111'
docker start ollama
docker exec ollama ollama list # model hiện tại qwen2.5:3b; không tự tải model khác
$env:DOCKER_BUILDKIT = '0'
docker build -t bizconnect-ai:admin-token-dev services/ai-service
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
docker run --rm --network bizconnect-local --env-file $EnvFile bizconnect-ai:admin-token-dev python -m alembic upgrade head
if ($LASTEXITCODE -ne 0) { throw 'Migration failed' }
docker run --rm --network bizconnect-local --env-file $EnvFile bizconnect-ai:admin-token-dev python -m alembic check
if ($LASTEXITCODE -ne 0) { throw 'Schema drift' }
# Thay riêng AI Development container cũ khi muốn chạy source mới; giữ DB/Ollama.
if (docker ps -a --filter "name=^/$AiName$" --format '{{.Names}}') {
    docker stop $AiName
    docker rm $AiName
}
docker run -d --name $AiName --network bizconnect-local -p '127.0.0.1:58080:8080' --env-file $EnvFile --mount "type=bind,source=$Public,target=/keys/public.pem,readonly" bizconnect-ai:admin-token-dev
if ($LASTEXITCODE -ne 0) { throw 'AI startup failed' }
Invoke-RestMethod "$AiUrl/health"
Invoke-RestMethod "$AiUrl/health/ready"
Invoke-WebRequest -UseBasicParsing "$AiUrl/swagger" | Select-Object StatusCode
$Schema = Invoke-RestMethod "$AiUrl/swagger/v1/swagger.json"
@($Schema.paths.PSObject.Properties).Count # 20 paths / 21 operations; configuration path có GET + PUT
```

App/UID1654, containerHTTP8080; network `bizconnect-local`, provider
`http://ollama:11434`. Host58080 chỉ Development, canonical port vẫn unresolved.
JWT tool là Development riêng; chưa phải IAM issuer Production.

### 2. Tạo samples an toàn và refresh JWT

Không đưa tài liệu khách hàng vào source. Samples tổng hợp nằm trong ignored
`.local/upload-samples`; container tooling mount service, runtime không mount
samples/private key. Helper dưới đây dùng dependencies đã có trong image,
không thêm PDF-generation runtime package.

```powershell
@'
from pathlib import Path
import sys
sys.path.insert(0, 'tests')
from document_fixtures import pdf_bytes, docx_bytes
folder = Path('.local/upload-samples'); folder.mkdir(parents=True, exist_ok=True)
(folder/'reference.txt').write_text('BizConnect TXT verification document. The internal TXT verification phrase is ORANGE-COMET-7421.', encoding='utf-8')
(folder/'reference.pdf').write_bytes(pdf_bytes('BizConnect PDF nebula verification phrase is PDF-NEBULA-3819.'))
(folder/'reference.docx').write_bytes(docx_bytes('BizConnect DOCX aurora verification phrase is DOCX-AURORA-5294.', 'Table vega verification phrase is TABLE-VEGA-6382.'))
(folder/'scanned.pdf').write_bytes(pdf_bytes(image_only=True))
print('Synthetic samples generated')
'@ | docker run --rm -i --user 0 --env AI_ENVIRONMENT=Development --mount "type=bind,source=$Service,target=/workspace" -w /workspace bizconnect-ai:admin-token-dev python -
if ($LASTEXITCODE -ne 0) { throw 'Sample generation failed' }
$Samples = Join-Path $Local 'upload-samples'
$Source = 'upload-' + [guid]::NewGuid().ToString('N')
function New-DevToken {
    docker run --rm --user 0 --env AI_ENVIRONMENT=Development --mount "type=bind,source=$Service,target=/workspace" -w /workspace bizconnect-ai:admin-token-dev python scripts/dev_generate_service_jwt.py
    if ($LASTEXITCODE -ne 0) { throw 'Token tool failed' }
    $script:Jwt = (Get-Content -Raw -LiteralPath (Join-Path $Local 'iam\service.jwt')).Trim()
}
New-DevToken
```

### 3. Upload đủ TXT/PDF/DOCX

```powershell
foreach ($Extension in @('txt','pdf','docx')) {
    $File = Join-Path $Samples "reference.$Extension"
    $Response = curl.exe --silent --show-error --fail-with-body -H "Authorization: Bearer $Jwt" -H 'X-Correlation-Id: upload-smoke' -F "file=@$File" -F "tenant_id=$Tenant" -F 'source_type=APPROVED_UPLOAD' -F "external_source_id=$Source" -F "external_document_id=$Extension" -F 'source_version=v1' "$AiUrl/internal/ai/context/files"
    if ($LASTEXITCODE -ne 0) { throw "$Extension upload failed" }
    $Uploaded = $Response | ConvertFrom-Json
    $Uploaded # chỉ metadata, không full text/chunks
}
$Scanned = Join-Path $Samples 'scanned.pdf'
curl.exe --silent --show-error -H "Authorization: Bearer $Jwt" -H 'X-Correlation-Id: upload-scanned' -F "file=@$Scanned" -F "tenant_id=$Tenant" -F 'source_type=APPROVED_UPLOAD' -F "external_source_id=$Source" -F 'external_document_id=scanned' -F 'source_version=v1' "$AiUrl/internal/ai/context/files"
# Expected: AI_DOCUMENT_TEXT_NOT_FOUND, HTTP422; không có chunks rỗng.
```

Fields bắt buộc: file, tenant_id, source_type, external_source_id,
external_document_id, source_version; tùy chọn title/expires_at. Một file,
metadata không trùng/không field lạ. Replay cùng version/text trả duplicate=true;
đổi text cùng version409; đổi source_version dùng transition hiện có.
Tên file<=255, không path/control. MIME/extension/structure phải phù hợp.

Giới hạn mặc định: file10MiB; multipart tổng<=10MiB+64KiB; JSON256KiB vẫn giữ nguyên.
PDF200pages; DOCX1000entries/50MiB expanded/100:1 mỗi entry; text100000chars.
Observed bytes được đếm dù Content-Length thiếu/sai. Form đóng temporary spool;
raw file không persist, context text đã duyệt có persist trong chunks.
Hai parser threads/process; không phải CPU/memory sandbox hoặc zero-copy streaming.
Không giải nén ZIP ra đường dẫn, không tải URL, không OCR/vector engine mới.

### 4. Grounded assistant cho từng format và bảng DOCX

```powershell
$Utf8 = New-Object System.Text.UTF8Encoding($false)
$Cases = @(
    @{format='TXT'; query='TXT verification'; question='What is the internal TXT verification phrase? Reply with only the exact phrase.'; marker='ORANGE-COMET-7421'},
    @{format='PDF'; query='nebula'; question='What is the PDF nebula verification phrase? Reply with only the exact phrase.'; marker='PDF-NEBULA-3819'},
    @{format='DOCX paragraph'; query='aurora'; question='What is the DOCX aurora verification phrase? Reply with only the exact phrase.'; marker='DOCX-AURORA-5294'},
    @{format='DOCX table'; query='vega'; question='What is the table vega verification phrase? Reply with only the exact phrase.'; marker='TABLE-VEGA-6382'}
)
foreach ($Case in $Cases) {
    New-DevToken # lifetime300s; refresh trước mỗi model call
    $Body = @{tenant_id=$Tenant; user_message=$Case.question; retrieval_query=$Case.query; source_types=@('APPROVED_UPLOAD')} | ConvertTo-Json -Depth 5
    $BodyFile = Join-Path $Samples 'assistant-request.json'
    [System.IO.File]::WriteAllText($BodyFile, $Body, $Utf8)
    $Response = curl.exe --silent --show-error --fail-with-body --max-time 130 -H "Authorization: Bearer $Jwt" -H 'X-Correlation-Id: upload-rag-smoke' -H 'Content-Type: application/json' --data-binary "@$BodyFile" "$AiUrl/internal/ai/assistant/answer"
    if ($LASTEXITCODE -ne 0) { throw "$($Case.format) request failed" }
    $Answer = $Response | ConvertFrom-Json
    if ($Answer.status -ne 'SUCCEEDED' -or $Answer.content -notlike "*$($Case.marker)*" -or $Answer.retrieved_chunk_count -lt 1) { throw "$($Case.format) grounding failed" }
    $ExecutionId = $Answer.execution_id
    "$($Case.format): PASS, execution=$ExecutionId"
}
Remove-Variable Jwt
```

RAG query là lexical `plainto_tsquery('simple')`, dùng từ khóa tồn tại trong tài
liệu. Không có đủ context trả404, không tự thêm kiến thức ngoài. File nhiều chunks
chỉ gửi top-k và context đã chọn trong8000encoded chars; không gửi full file.
Upload/query tenant khác không được thấy chunks của tenant này. Model output vẫn
untrusted/advisory; PASS transport/grounding không phải UAT/chất lượng model.

### 5. Kiểm tra usage của execution (operator read-only)

Không có public/admin token-statistics API. Lệnh Docker dưới đây là kiểm tra
operator trên đúng AI DB, dùng ai_user đã cấu hình, không cần viết SQL tay và
không hiển thị connection string. `$ExecutionId` lấy từ response thật ở trên.

```powershell
@'
import asyncio, json, sys
from uuid import UUID
from app.core.config import Settings
from app.db.session import Database
from app.models import AiExecution
async def main():
    settings = Settings(); database = Database(settings.connection_string.get_secret_value())
    try:
        async with database.sessions() as session:
            row = await session.get(AiExecution, UUID(sys.argv[1]))
            if row is None: raise RuntimeError('Execution not found')
            print(json.dumps({'execution_id':str(row.id), 'status':row.status, 'input_tokens':row.input_tokens,
                'output_tokens':row.output_tokens, 'total_tokens':row.total_tokens}))
    finally: await database.close()
asyncio.run(main())
'@ | docker exec -i $AiName python - $ExecutionId
```

### Token Usage and Limits / Super Admin boundary

Usage thật từ provider được lưu vào AiExecution; thiếu hoặc mâu thuẫn usage giữ
NULL/UNKNOWN và quota dùng ESTIMATED_RESERVATION. Ước lượng input dựa trên final
system+RAG+history+current content: ceil(chars/4), không phải tokenizer chính xác.
Output=min(model,tenant,application request,remaining daily/monthly-input); nếu
mọi limit đều NULL, reservation output có default4096 cấu hình được.
Daily/monthly UTC quota và reservation/reconciliation đã có; per-user/plan/cost/
Billing entitlement chưa có. JWT authentication không phải AI model token.

DIRECT SUPER_ADMIN USER AUTHORIZATION: **NOT IMPLEMENTED / NOT VERIFIED**.
IAM checkout vẫn là scaffold. SERVICE-MEDIATED AI ADMIN CONFIGURATION: **IMPLEMENTED**.
Admin service JWT phải qua general allowlist rồi exact admin allowlist riêng;
mặc định rỗng. Không X-Role/X-Admin/identity tự khai; không trả/lưu raw provider key.
Các lệnh quản trị đã chạy thật nằm ở phần cuối tài liệu này.

### Historical document feature verification (before conversation memory)

- Baseline trước feature:16/16 PASS,49.18s. Sau feature:18/18 PASS,63.74s,
  0failed/0skipped; chỉ thêm hai broad workflows, không thêm test19.
- Build/pip check/import/AST PASS. PostgreSQL18.6,ai_db/ai_user:12tables,
  143columns,5migrations,13internal RESTRICT/0externalFK,56CHECK,12UNIQUE;
  clean/repeat migration và Alembic check PASS, no drift.
- Docker app/UID1654/8080, không bundle DB/Ollama/signing keys/samples;
  Development12paths/12operations; Production Swagger/OpenAPI/ReDoc404.
- Real TXT/PDF/DOCX paragraph/table RAG PASS; scannedPDF safe rejection;
  original JSON/auth/capability workflows vẫn PASS. Không sửa prompt registry/v1,
  schema/migrations, sibling services, gateway, Compose hoặc Report5 master.
- Parser libraries:python-multipart0.0.32,pypdf6.19.0,python-docx1.2.0.
  Source/runtime/persistence scans không có secret leak hoặc cross-service DB access.

Samples chỉ dữ liệu tổng hợp ở client ignored folder; có thể xóa từng file khi
không cần. Không xóa database/volume/model để cleanup. Không in/log body/token;
không coi Development issuer là IAM Production đã triển khai.

## Bounded Conversation Memory

Đã kiểm chứng với Ollama thật `qwen2.5:3b` trên `bizconnect-local`:
lượt2 nhớ `BLUE-ORBIT-9182` từ history; câu hỏi lượt2 không gửi lại mã, RAG không
chứa mã. Conversation thứ hai cùng actor không nhớ mã. Restart **chỉ AI** vẫn
nhớ; TXT/PDF/DOCX RAG vẫn hoạt động sau restart. Inactive/expired409.
Forwarder E2E tạm chỉ kiểm tra role/count/boolean trong RAM, không ghi body/JWT;
payload lượt2 = system,user(RAG),user(history),assistant(history),user(current).
Provider route đã khôi phục `http://ollama:11434`; forwarder không cần khi sử dụng.

Actual provider usage (input/output/total), không phải ước lượng:

| Request | Usage |
| --- | --- |
| Turn1 | 228 / 100 / 328 |
| Turn2 | 347 / 10 / 357 |
| Conversation khác | 217 / 23 / 240 |
| Sau restart AI | 376 / 10 / 386 |

Các giá trị này là kết quả lần chạy đã kiểm chứng, không phải giá trị cố định.
Current PostgreSQL18.6 `ai_db`/`ai_user`: **16 tables /184 columns /7 migrations**,
18 internal RESTRICT/0externalFK,72CHECK,16UNIQUE,16PK,51indexes(38unique/2GIN),
head `b7d402ce18a9`, no drift. Clean/repeat/downgrade/re-upgrade chỉ trong DB test
disposable đều PASS. Historical Report5 giữ nguyên.
Automated hiện tại: **23 discovered /23 passed /0 failed /0 skipped,74.70s**;
18 workflows gốc giữ nguyên, chỉ thêm hai workflow conversation.

### PowerShell đã chạy: tạo, hai lượt, isolation, restart, deactivate

Chạy từ repository root, với container Development mới `bizconnect-ai:admin-token-dev`
đã migrate theo các bước trên. Nếu còn container image cũ, recreate **chỉ AI**
bằng lệnh sau; giữ nguyên DB/Ollama/volume, không dùng `docker compose down -v`.

```powershell
$Service = Join-Path (Get-Location) 'services\ai-service'
$EnvFile = Join-Path $Service '.local\ollama-dev.env'
$Public = Join-Path $Service '.local\iam\public.pem'
docker build -t bizconnect-ai:admin-token-dev services/ai-service
docker run --rm --network bizconnect-local --env-file $EnvFile bizconnect-ai:admin-token-dev python -m alembic upgrade head
docker run --rm --network bizconnect-local --env-file $EnvFile bizconnect-ai:admin-token-dev python -m alembic check
docker stop bizconnect-ai-ollama-dev
docker rm bizconnect-ai-ollama-dev
docker run -d --name bizconnect-ai-ollama-dev --network bizconnect-local -p '127.0.0.1:58080:8080' --env-file $EnvFile --mount "type=bind,source=$Public,target=/keys/public.pem,readonly" bizconnect-ai:admin-token-dev
```

Token và private key chỉ trong ignored Development tooling; không in ra terminal.
Swagger: `http://127.0.0.1:58080/swagger`. Host58080 chỉ là local test port.

```powershell
$ErrorActionPreference = 'Stop'
$AiUrl = 'http://127.0.0.1:58080'
$Tenant = '11111111-1111-4111-8111-111111111111'
$Run = [guid]::NewGuid().ToString('N')
function New-Token {
    docker run --rm --user 0 --env AI_ENVIRONMENT=Development --mount "type=bind,source=$Service,target=/workspace" -w /workspace bizconnect-ai:admin-token-dev python scripts/dev_generate_service_jwt.py | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Token tool failed' }
}
function Invoke-Ai($Method, $Path, $Body, $Step) {
    $Jwt = (Get-Content -Raw (Join-Path $Service '.local\iam\service.jwt')).Trim()
    $Headers = @{Authorization="Bearer $Jwt"; 'X-Correlation-Id'="memory-$Run-$Step"; 'Idempotency-Key'="memory-$Run-$Step"}
    Invoke-RestMethod -Method $Method -Uri "$AiUrl/internal/ai/$Path" -Headers $Headers -ContentType 'application/json' -Body ($Body | ConvertTo-Json -Depth 10) -TimeoutSec 125
}
New-Token
Invoke-Ai PUT 'context/documents' @{
    tenant_id=$Tenant; source_type='CONVERSATION_E2E'; external_source_id="memory-$Run";
    external_document_id='reference'; source_version='v1';
    content='memoryguide is a harmless reference for bounded conversation demonstrations. It contains no temporary code.'
} 'context' | Out-Null
$Identity = @{tenant_id=$Tenant; external_actor_id="dev-actor-$Run"}
$Conversation = Invoke-Ai POST 'conversations' $Identity 'create'
$ConversationId = $Conversation.conversation_id
$Turn = @{
    tenant_id=$Tenant; external_actor_id=$Identity.external_actor_id;
    conversation_id=$ConversationId; retrieval_query='memoryguide';
    source_types=@('CONVERSATION_E2E');
    user_message='My temporary conversation code is BLUE-ORBIT-9182. Remember it for this conversation.'
}
$One = Invoke-Ai POST 'assistant/answer' $Turn 'one'
$Turn.user_message = 'What temporary conversation code did I tell you earlier?'
$Two = Invoke-Ai POST 'assistant/answer' $Turn 'two'
if ($Two.content -notmatch 'BLUE-ORBIT-9182') { throw 'Recall failed' }
$Two.content
$Replay = Invoke-Ai POST 'assistant/answer' $Turn 'two'
if (-not $Replay.duplicate -or $null -ne $Replay.content -or $Replay.execution_id -ne $Two.execution_id) { throw 'Replay failed' }

$Other = Invoke-Ai POST 'conversations' $Identity 'other'
$Turn.conversation_id = $Other.conversation_id
$Isolated = Invoke-Ai POST 'assistant/answer' $Turn 'isolated'
if ($Isolated.content -match 'BLUE-ORBIT-9182') { throw 'Cross-conversation leak' }
$Isolated.content
```

Không gửi lại mã trong câu hỏi lượt2. `external_actor_id` do upstream chịu trách
nhiệm xác thực; AI chỉ bind tenant+actor+JWT subject+conversation UUID.
Conversation sai tenant/actor/service404, không tiết lộ tồn tại.

```powershell
$PgStart = docker inspect bizconnect-ai-ollama-dev-db --format '{{.State.StartedAt}}'
$OllamaStart = docker inspect ollama --format '{{.State.StartedAt}}'
docker restart bizconnect-ai-ollama-dev | Out-Null
for ($i=0; $i -lt 20; $i++) {
    try {
        $Ready = Invoke-RestMethod "$AiUrl/health/ready"
        if ($Ready.status -eq 'ready') { break }
    } catch { Start-Sleep -Milliseconds 500 }
}
if ($Ready.status -ne 'ready') { throw 'Readiness failed' }
if ((docker inspect bizconnect-ai-ollama-dev-db --format '{{.State.StartedAt}}') -ne $PgStart) { throw 'DB restarted' }
if ((docker inspect ollama --format '{{.State.StartedAt}}') -ne $OllamaStart) { throw 'Ollama restarted' }
New-Token
$Turn.conversation_id = $ConversationId
$Restart = Invoke-Ai POST 'assistant/answer' $Turn 'restart'
if ($Restart.content -notmatch 'BLUE-ORBIT-9182') { throw 'Restart recall failed' }
$Restart.content

Invoke-Ai POST "conversations/$ConversationId/deactivate" $Identity 'deactivate'
try {
    Invoke-Ai POST 'assistant/answer' $Turn 'inactive' | Out-Null
    throw 'Inactive accepted'
} catch {
    if ($_.Exception.Response.StatusCode.value__ -ne 409 -or $_.ErrorDetails.Message -notmatch 'AI_CONVERSATION_INACTIVE') { throw }
}
$Expiring = Invoke-Ai POST 'conversations' @{
    tenant_id=$Tenant; external_actor_id=$Identity.external_actor_id;
    expires_at=[DateTimeOffset]::UtcNow.AddSeconds(2).ToString('o')
} 'expiring'
Start-Sleep -Seconds 3
$Turn.conversation_id = $Expiring.conversation_id
try {
    Invoke-Ai POST 'assistant/answer' $Turn 'expired' | Out-Null
    throw 'Expired accepted'
} catch {
    if ($_.Exception.Response.StatusCode.value__ -ne 409 -or $_.ErrorDetails.Message -notmatch 'AI_CONVERSATION_EXPIRED') { throw }
}
```

Defaults: message4000chars, stored200messages, history20messages/12000chars,
combined32000chars, TTL30days(1–90). Newest complete pairs, chronological order;
không truncate nội dung hay silently xóa turn. V1 stateless giữ nguyên; memory dùng
immutablev2 và fresh RAG. Replay metadata/content=null, không gọi/lưu lượt mới.
Lock PostgreSQL per UUID xuyên replicas, release bằng đóng NullPool connection
trên success/failure/timeout/cancellation; khác UUID không global lock.
USER/ASSISTANT pair + SUCCEEDED cùng transaction; provider/DB không atomic,
commit lỗi là safe failure, không retry provider.

Deactivation/expiry chặn sử dụng ngay, **không hard-delete ngay**. Purge chỉ khi
`AI_MAINTENANCE_ENABLED=true` và `AI_CONVERSATION_PURGE_AFTER_DAYS>0`; batch100,
updated_at cũ hơn cutoff và inactive hoặc expires_at cũ hơn cutoff; children trước
parent. Mặc định0 giữ rows vật lý; active unexpired/recent inactive được bảo vệ.
History là application data nhạy cảm: không log body/history, không lưu JWT,
system/RAG bundle/provider envelope. Không cross-conversation/personal memory,
summarization, exact tokenizer, direct Super Admin user auth, Internet provider hoặc RabbitMQ.
Daily/monthly operational quota qua admin-service đã có; per-user/plan/cost chưa có.
Real IAM service-token issuance vẫn unresolved; local signer không thay thế IAM.

## AI Administration and Token Budget

Các lệnh PowerShell 5.1 dưới đây đã được chạy trong lượt audit admin/token.
Prerequisite: phần setup ở trên đã có AI DB riêng, Ollama `qwen2.5:3b`, public
trust và `.local/ollama-dev.env`. Không in file env/key/JWT. Port58080 chỉ Development.
Không phải direct Super Admin user API: upstream service phải xác thực/authorize
admin người dùng. JWT chỉ nhận diện backend service; quota đếm **model input+output**.

### 1. Cấu hình admin-service riêng và recreate chỉ AI

```powershell
$Service = Join-Path (Get-Location) 'services\ai-service'
$EnvFile = Join-Path $Service '.local\ollama-dev.env'
$Lines = @(Get-Content -LiteralPath $EnvFile | Where-Object {
    -not $_.StartsWith('AI_ALLOWED_SERVICE_SUBJECTS=') -and
    -not $_.StartsWith('AI_ADMIN_SERVICE_SUBJECTS=')
})
$Lines += 'AI_ALLOWED_SERVICE_SUBJECTS=ollama-api-test-client,ollama-ai-admin-client'
$Lines += 'AI_ADMIN_SERVICE_SUBJECTS=ollama-ai-admin-client'
$Lines | Set-Content -LiteralPath $EnvFile -Encoding ASCII
docker build -t bizconnect-ai:admin-token-dev services/ai-service
if ($LASTEXITCODE -ne 0) { throw 'AI build failed' }
docker run --rm --network bizconnect-local --env-file $EnvFile bizconnect-ai:admin-token-dev python -m alembic upgrade head
if ($LASTEXITCODE -ne 0) { throw 'AI migration failed' }
docker run --rm --network bizconnect-local --env-file $EnvFile bizconnect-ai:admin-token-dev python -m alembic check
if ($LASTEXITCODE -ne 0) { throw 'AI schema drift' }
$Public = Join-Path $Service '.local\iam\public.pem'
docker rm -f bizconnect-ai-ollama-dev | Out-Null
docker run -d --name bizconnect-ai-ollama-dev --network bizconnect-local --env-file $EnvFile --mount "type=bind,source=$Public,target=/keys/public.pem,readonly" -p 127.0.0.1:58080:8080 bizconnect-ai:admin-token-dev
```

Không restart/xóa DB hoặc Ollama. Admin mặc định rỗng, không tự bật trong Production;
chỉ cấp subject trên ở external Development config. Mọi admin subject phải thuộc
general allowlist, exact match, tối đa100, không wildcard/blank. Config sai chặn startup.

### 2. Token Development và helper dùng chung

```powershell
$Base = 'http://127.0.0.1:58080'
$Tenant = '11111111-1111-4111-8111-111111111111'
$Run = [guid]::NewGuid().ToString('N')
function New-Token($Subject) {
    docker run --rm --user 0 --env AI_ENVIRONMENT=Development --mount "type=bind,source=$Service,target=/workspace" -w /workspace bizconnect-ai:admin-token-dev python scripts/dev_generate_service_jwt.py --subject $Subject | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Token tooling failed' }
    return (Get-Content -Raw -LiteralPath (Join-Path $Service '.local\iam\service.jwt')).Trim()
}
$Admin = New-Token 'ollama-ai-admin-client'
$Caller = New-Token 'ollama-api-test-client'
$AdminHeaders = @{Authorization="Bearer $Admin";'X-Correlation-Id'="admin-$Run"}
$CallHeaders = @{Authorization="Bearer $Caller";'X-Correlation-Id'="call-$Run"}
function Api($Method,$Path,$Body,$Headers=$AdminHeaders) {
    $Params = @{Method=$Method;Uri="$Base$Path";Headers=$Headers;TimeoutSec=120;ContentType='application/json'}
    if ($null -ne $Body) { $Params.Body = ConvertTo-Json -InputObject $Body -Depth 10 -Compress }
    return Invoke-RestMethod @Params
}
```

NOT A REAL IAM TOKEN; token sống300s. Hết hạn thì chạy lại New-Token và cập nhật
Authorization tương ứng. Không mount private key vào runtime. Swagger dùng token
admin mới cho admin routes; normal subject403 dù có X-Role. Anonymous/invalidJWT401.

### 3. Provider Management / Model Management / Tenant AI Configuration

```powershell
$Providers = Api Get '/internal/ai/admin/providers' $null
$Models = Api Get '/internal/ai/admin/models' $null
$Provider = $Providers | Where-Object {$_.code -eq 'ollama-local'}
$Model = $Models | Where-Object {$_.code -eq 'ollama-local-chat'}
$ProviderBody = @{
    display_name=$Provider.display_name;provider_kind='LOCAL';adapter_type='OPENAI_COMPATIBLE'
    base_url='http://ollama:11434';secret_reference=$null;is_enabled=$true
}
Api Put '/internal/ai/admin/providers/ollama-local' $ProviderBody
$ModelBody = @{
    provider_code='ollama-local';display_name=$Model.display_name
    provider_model_name=$Model.provider_model_name;model_kind='CHAT'
    context_window=32768;max_output_tokens=512;is_enabled=$true
}
Api Put '/internal/ai/admin/models/ollama-local-chat' $ModelBody
Api Get "/internal/ai/admin/tenants/$Tenant/configuration" $null
$Config = @{
    default_provider_code='ollama-local';default_model_code='ollama-local-chat'
    is_enabled=$true;max_output_tokens=256
    daily_total_token_budget=100000;monthly_total_token_budget=1000000
}
Api Put "/internal/ai/admin/tenants/$Tenant/configuration" $Config
```

PUT là full replacement; nullable bỏ qua sẽ thànhNULL. Code ổn định, model code
scoped theo provider_code. Secret chỉ env://NAME reference; NULL xóa reference.
Model/provider identity đã có execution không được đổi gây sai lịch sử409.
Enabled tenant phải dùng enabled CHAT defaults cùng provider; disabled preconfiguration
được phép. Limit positive/null; zero/negative/oversize422. Daily UTC Budget=00:00→ngày
sau; Monthly UTC Budget=ngày1→tháng sau, không rolling30days. NULL unlimited, không phải0.
Giảm budget không xóa used/reserved; tăng áp dụng ngay. Không DELETE/reset usage API.

### 4. Token Usage Query trước/sau grounded assistant

```powershell
$Before = Api Get "/internal/ai/admin/tenants/$Tenant/token-usage" $null
$Context = @{
    tenant_id=$Tenant;source_type='APPROVED';external_source_id="admin-$Run"
    external_document_id="admin-doc-$Run";source_version='v1'
    content='Admin budget verification reference is BUDGET-RAG-73. Association members discuss solar partnerships.'
}
Api Put '/internal/ai/context/documents' $Context $CallHeaders
$Question = @{
    tenant_id=$Tenant;retrieval_query='budget verification reference'
    user_message='What is the admin budget verification reference? Answer concisely.'
}
$H = @{}+$CallHeaders; $H['Idempotency-Key'] = "assistant-$Run"
$Answer = Api Post '/internal/ai/assistant/answer' $Question $H
$Answer
$After = Api Get "/internal/ai/admin/tenants/$Tenant/token-usage" $null
$Before.daily; $After.daily
$After.daily.used_tokens - $Before.daily.used_tokens
```

Usage trả daily/monthly: period_start/end,budget,used_tokens,reserved_tokens,
remaining_tokens,unlimited,reset_at. Unlimited remainingNULL; finite remaining>=0.
Ranking/upload/extraction/chunking/retrieval/persistence không gọi model nên không
tiêu quota. Explanation/assistant/engagement đi qua shared execution budget.

### 5. 429 Budget Rejection → tăng budget → retry key mới

```powershell
$Small = @{}+$Config
$Small['daily_total_token_budget']=1; $Small['monthly_total_token_budget']=1
Api Put "/internal/ai/admin/tenants/$Tenant/configuration" $Small
$H = @{}+$CallHeaders; $H['Idempotency-Key'] = "blocked-$Run"
try {
    Api Post '/internal/ai/assistant/answer' $Question $H | Out-Null
    throw 'Budget request unexpectedly succeeded'
} catch {
    if (-not $_.Exception.Response -or [int]$_.Exception.Response.StatusCode -ne 429) { throw }
    if ($_.ErrorDetails.Message) { $Failure=$_.ErrorDetails.Message | ConvertFrom-Json } else {
        $Reader=New-Object System.IO.StreamReader($_.Exception.Response.GetResponseStream())
        $Failure=$Reader.ReadToEnd() | ConvertFrom-Json
    }
    if ($Failure.code -ne 'AI_TOKEN_BUDGET_EXCEEDED') { throw 'Unexpected failure' }
}
Api Put "/internal/ai/admin/tenants/$Tenant/configuration" $Config
$H = @{}+$CallHeaders; $H['Idempotency-Key'] = "raised-$Run"
Api Post '/internal/ai/assistant/answer' $Question $H
Api Get "/internal/ai/admin/tenants/$Tenant/token-usage" $null
```

Reservation/Reconciliation dùng PostgreSQL advisory transaction lock theo tenant;
conversation lock trước tenant lock. Commit reservation rồi mới gọi provider,
không giữ tenant lock/SQL transaction trong network I/O. Replay không charge lại.
Actual vs Estimated Usage: actual từ provider finalizes ACTUAL_PROVIDER_USAGE;
missing/contradictory usage charge full reservation với ESTIMATED_RESERVATION,
không ghi estimate thành AiExecution actual. Clear failure release; timeout/cancel/
crash chưa rõ giữ RESERVED, Stale Reservation Recovery mặc định600s/batch100 qua
startup/existing maintenance finalize conservative. Không worker/retry thứ hai.
Exact Tokenizer Limitation: ceil(final content chars/4) không chính xác tuyệt đối;
actual overrun được giữ thật, quota sau đó chặn. Mọi cap NULL dùng output reservation
default4096 (AI_TOKEN_RESERVATION_DEFAULT_OUTPUT_TOKENS); không thêm time quota.

Kết quả thật qwen2.5:3b: assistant461/9/470, engagement558/56/614, conversation
494/26/520 rồi542/16/558, raised retry461/9/470. Tổng2632 khớp usage provider,
execution, reservation finalized và delta daily/monthly; reserved0. Estimate history
412→455, actual input494→542. Fixture chỉ giữ số liệu/role/call-count trong memory;
429 gây0 provider calls, fixture đã gỡ và provider URL đã trả về http://ollama:11434.
TXT/PDF/DOCX RAG, AI-only restart/history4, fresh-conversation history0/deactivation PASS.
23/23 automated workflows,74.70s;16tables/184columns/7migrations,no drift.
Per-user/plan/cost, real IAM issuance, Internet provider và Billing entitlements chưa có.

## Event Planning structured-output stabilization

Rebuild current source before using Event Planning:

```powershell
docker build -t bizconnect-ai:event-planning-stability services/ai-service
```

Keep the same external environment/public-key mount and `bizconnect-local` network;
provider URL remains `http://ollama:11434`, actual model `qwen2.5:3b` (Ollama0.32.5).
The adapter sends an application-owned JSON schema generated from the strict proposal
DTO; callers cannot choose it. The prompt shows exact agenda fields. No output repair,
automatic retry, fallback model or permissive validation was added.

Three sequential real API scenarios passed: manufacturing/technology932tokens,
online SME digital transformation874tokens, logistics networking935tokens.
Each used one Ollama call; replay used none. Actual usage matched daily/monthly
deltas, reserved0. Temporary2048 output limits were restored to model512/tenant256.
The normal256 cap may still truncate a proposal and safely return502.
Fresh suite25/25 (88.56s); schema16tables/184columns/7migrations, no drift.
This is local Development verification, not live IAM token issuance or guaranteed
Event quality. Apply-to-DRAFT, smart Company/B2B context and entitlements remain deferred.
