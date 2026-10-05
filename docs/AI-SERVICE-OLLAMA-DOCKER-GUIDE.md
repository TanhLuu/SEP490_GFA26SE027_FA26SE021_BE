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
AI image `bizconnect-ai:ollama-dev`, container `bizconnect-ai-ollama-dev`,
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
$env:DOCKER_BUILDKIT = '0' # legacy builder đã dùng trong kiểm chứng Docker Desktop này
docker build -t bizconnect-ai:ollama-dev services/ai-service
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
function New-DevToken {
    docker run --rm --user 0 --env AI_ENVIRONMENT=Development --mount "type=bind,source=$Service,target=/workspace" -w /workspace bizconnect-ai:ollama-dev python scripts/dev_generate_service_jwt.py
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
docker build -t bizconnect-ai:ollama-dev services/ai-service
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
docker run --rm --network $Network --env-file $EnvFile bizconnect-ai:ollama-dev python -m alembic upgrade head
if ($LASTEXITCODE -ne 0) { throw 'Migration failed; verify AI-only DB/role/config' }
docker run --rm --network $Network --env-file $EnvFile bizconnect-ai:ollama-dev python -m alembic check
if ($LASTEXITCODE -ne 0) { throw 'Schema drift' }
docker run --rm --network $Network --env-file $EnvFile bizconnect-ai:ollama-dev python -m app.db.seed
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
    docker run -d --name $AiName --network $Network -p '127.0.0.1:58080:8080' --env-file $EnvFile --mount "type=bind,source=$Public,target=/keys/public.pem,readonly" bizconnect-ai:ollama-dev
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
Development OpenAPI `/swagger/v1/swagger.json`: 11 paths/11 operations;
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

Thành công: SUCCEEDED, content và retrieved_chunk_count >0. Content chỉ transient;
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

## Regression và bằng chứng

Giữ chính xác 16 pytest workflows; mở rộng seed workflow trong test hiện có.
Kiểm tra triple opt-in, Production không seed, validation model/tenant/URL,
LOCAL/no secret, idempotency/concurrency, update owned rows và rollback khi
provider/model/tenant row có ownership khác. Không thêm migration hay endpoint.
Report 5 lịch sử Phase8 không sửa. Kết quả chạy fresh được báo riêng trong task.
Controlled provider tests không chứng minh Ollama thật đã hoạt động.

Fresh post-release verification: **16 discovered / 16 passed / 0 failed / 0 skipped,
75.77s**. Dependency/import/AST PASS; PostgreSQL18.6 (`ai_user`, AI-only `ai_db`):
12 tables/143 columns/5 migrations, 13 internal RESTRICT/0 external FKs,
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
