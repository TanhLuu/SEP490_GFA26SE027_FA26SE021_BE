using System.Data.Common;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text.Json;
using System.Xml.Linq;

// This operator writes Development user-secrets only. It never connects to a database or starts services.
try
{
    if (args.Length != 1) throw new InvalidOperationException("Pass the repository root.");
    var repo = Path.GetFullPath(args[0]);
    var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    var root = Path.Combine(local, "BizConnect", "DevelopmentInfrastructure");
    if (Path.GetFullPath(root).StartsWith(repo + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException("Secrets must stay outside the repository.");
    Files.ProtectDirectory(root);
    using var lease = new FileStream(Path.Combine(root, ".bootstrap.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    var keyRoot = Path.Combine(root, "keys");
    Files.ProtectDirectory(keyRoot);
    var names = new Dictionary<string, string> {
        ["iam"] = "IAM", ["platform-tenant"] = "PlatformTenant", ["company-membership"] = "CompanyMembership",
        ["community-event"] = "CommunityEvent", ["b2b-networking"] = "B2BNetworking", ["billing-payment"] = "BillingPayment",
        ["notification"] = "Notification", ["insights-audit"] = "InsightsAudit"
    };
    var stores = names.ToDictionary(p => p.Key, p => new SettingsStore(repo, p.Key, p.Value));
    var iam = stores["iam"]; var platform = stores["platform-tenant"]; var company = stores["company-membership"];
    var community = stores["community-event"]; var b2b = stores["b2b-networking"]; var billing = stores["billing-payment"];
    var notification = stores["notification"]; var insights = stores["insights-audit"];
    using var companyDefaults = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(repo, "services", "company-membership-service", "src", "BizConnect.CompanyMembership.API", "appsettings.json")));
    const string machineIssuer = "https://bizconnect.local/development-services";
    const string aiAudience = "ai-service";

    var iamDefault = Path.Combine(local, "BizConnect", "IAM", "DevelopmentKeys");
    Files.ProtectDirectory(iamDefault);
    var iamSigner = SigningKey.Configure(iam, "Jwt", "iam-development-v1", iam.Get("Jwt:Issuer") ?? "https://localhost:5100",
        Path.Combine(iamDefault, "jwt-private.pem"), pathMode: true, publicPath: iam.Get("Jwt:PublicKeyPath") ?? Path.Combine(iamDefault, "jwt-public.pem"));
    iam.Set("Jwt:Audience", iam.Get("Jwt:Audience") ?? "bizconnect.local");
    foreach (var (store, prefix) in new[] {
        (platform, "Jwt"), (company, "CompanyUserAuthentication"), (community, "Jwt"),
        (b2b, "B2BUserAuthentication"), (billing, "BillingUserAuthentication"), (insights, "InsightsUserAuthentication") })
    {
        Trust(store, prefix, iamSigner);
        store.Set(prefix + ":Audience", iam.Get("Jwt:Audience")!);
        store.Set(prefix + ":IamBaseUrl", "https://localhost:5100/");
    }
    platform.Set("Jwt:UseJwks", "true");

    SigningKey Key(SettingsStore store, string prefix, string label, bool path = false, bool ai = false)
        => SigningKey.Configure(store, prefix, label + "-development-v1",
            ai ? machineIssuer : store.Get(prefix + ":Issuer") ?? machineIssuer,
            Path.Combine(keyRoot, label + ".private.pem"), path);

    var platformMachine = Key(platform, "PlatformServiceCredentials", "platform-machine", true);
    Trust(iam, "PlatformServiceAuthentication", platformMachine);
    Trust(billing, "BillingPlatformServiceAuthentication", platformMachine);
    // Per-association schemas: Platform provisions t_<tenant> in Community, Company, Notification and AI with its machine
    // key before activation.
    var storageServices = new[] { community, company, notification };
    foreach (var target in storageServices)
    {
        Trust(target, "PlatformServiceAuthentication", platformMachine);
        target.Remove("TenantSchemas:Mode");
    }
    var companyIam = Key(company, "IamCompanyServiceAuthentication", "company-iam");
    company.Set("IamOwnerProvisioning:Enabled", company.Get("IamOwnerProvisioning:Enabled") ?? "true");
    Trust(iam, "CompanyServiceAuthentication", companyIam);
    Trust(platform, "CompanyQuotaAuthentication", companyIam);
    company.Set("PlatformQuotas:BaseUrl", "http://localhost:5201/");
    var iamTenantActivity = Key(iam, "TenantActivityAuthentication", "iam-tenant-activity");
    Trust(platform, "IamTenantActivityAuthentication", iamTenantActivity);
    iam.Set("TenantActivity:BaseUrl", "https://localhost:5200/");
    iam.Set("TenantActivity:AllowedAuthority", "localhost:5200");
    var billingActivity = Key(billing, "BillingActivityAuthentication", "billing-activity");
    foreach (var target in new[] { company, platform }) Trust(target, "BillingActivityAuthentication", billingActivity);
    billing.Set("ActivityAuthorities:CompanyBaseUrl", "https://localhost:5300/");
    billing.Set("ActivityAuthorities:CompanyAllowedAuthority", "localhost:5300");
    billing.Set("ActivityAuthorities:PlatformBaseUrl", "https://localhost:5200/");
    billing.Set("ActivityAuthorities:PlatformAllowedAuthority", "localhost:5200");
    var companyBilling = Key(company, "BillingServiceAuthentication", "company-billing");
    Trust(billing, "BillingServiceAuthentication", companyBilling);
    var communityMachine = Key(community, "CommunityLookupServiceAuthentication", "community-authorities");
    foreach (var target in new[] { platform, company }) Trust(target, "CommunityLookupAuthentication", communityMachine);
    // Community creates and reads event-fee invoices in Billing with the same machine key (own Billing trust prefix).
    Trust(billing, "BillingCommunityServiceAuthentication", communityMachine);
    community.Set("BillingEventFee:BaseUrl", "https://localhost:5600/"); community.Set("BillingEventFee:AllowedAuthority", "localhost:5600");
    var b2bMachine = Key(b2b, "B2BServiceAuthentication", "b2b-authorities");
    foreach (var target in new[] { platform, company }) Trust(target, "B2BLookupAuthentication", b2bMachine);
    Trust(company, "MembershipBenefitAuthentication", b2bMachine);
    b2b.Set("MembershipBenefits:BaseUrl", "https://localhost:5300/");
    b2b.Set("MembershipBenefits:AllowedAuthority", "localhost:5300");
    b2b.Set("MembershipBenefits:AllowLocalHttp", "false");
    company.Set("MembershipBenefits:TimeZone", company.Get("MembershipBenefits:TimeZone")
        ?? companyDefaults.RootElement.GetProperty("MembershipBenefits").GetProperty("TimeZone").GetString()
        ?? throw new InvalidOperationException("MembershipBenefits timezone must be configured."));
    var insightsMachine = Key(insights, "OwnerSync", "insights-owner", true, ai: true);
    foreach (var target in new[] { iam, platform, company, community, b2b, billing })
        Trust(target, "InsightsReadAuthentication", insightsMachine);
    var platformAi = Key(platform, "AiServiceAuthentication", "platform-ai", true, ai: true);
    var companyAi = Key(company, "AiServiceAuthentication", "company-ai", ai: true);
    var b2bAi = Key(b2b, "AiServiceAuthentication", "b2b-ai", ai: true);
    foreach (var caller in new[] { platform, company, b2b }) caller.Set("AiServiceAuthentication:Audience", aiAudience);

    var aiSettingsPath = Path.Combine(root, "ai.environment.json");
    var aiSettings = Files.ReadFlat(aiSettingsPath);
    var aiKeys = new[] { platformAi, companyAi, insightsMachine, b2bAi };
    if (aiKeys.Select(k => k.Kid).Distinct(StringComparer.Ordinal).Count() != aiKeys.Length)
        throw new InvalidOperationException("AI caller key IDs must be distinct; existing key material was not rotated.");
    var publicKeys = aiKeys.Select(k => new { kid = k.Kid, public_key_path = k.PublicPath }).ToArray();
    aiSettings["AI_ENVIRONMENT"] = "Development";
    aiSettings.TryAdd("AI_PROVIDER_TIMEOUT_SECONDS", "60");
    aiSettings["AI_IAM_ISSUER"] = machineIssuer; aiSettings["AI_IAM_AUDIENCE"] = aiAudience;
    aiSettings["AI_IAM_TRUSTED_KEYS_JSON"] = JsonSerializer.Serialize(publicKeys);
    aiSettings["AI_ALLOWED_SERVICE_SUBJECTS"] = "platform-tenant-service,company-membership-service,insights-audit-service,b2b-networking-service";
    aiSettings["AI_PLATFORM_ENTITLEMENT_KEY_ID"] = platformAi.Kid;
    aiSettings["AI_COMPANY_CONTEXT_KEY_ID"] = companyAi.Kid;
    aiSettings["AI_CONTEXT_WRITER_SERVICE_SUBJECTS"] = string.Join(",", (aiSettings.GetValueOrDefault("AI_CONTEXT_WRITER_SERVICE_SUBJECTS", "") + ",company-membership-service")
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.Ordinal));
    aiSettings["AI_ASSOCIATION_DOCUMENT_SOURCE_TYPE"] = company.Get("AiAssistant:AssociationDocumentSourceType")
        ?? companyDefaults.RootElement.GetProperty("AiAssistant").GetProperty("AssociationDocumentSourceType").GetString()
        ?? throw new InvalidOperationException("AiAssistant document source type must be configured.");
    aiSettings["AI_ADMIN_SERVICE_SUBJECTS"] = string.Join(",", (aiSettings.GetValueOrDefault("AI_ADMIN_SERVICE_SUBJECTS", "") + ",platform-tenant-service")
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.Ordinal));
    aiSettings["AI_INSIGHTS_ENGAGEMENT_KEY_ID"] = insightsMachine.Kid;
    aiSettings["AI_GRPC_ENABLED"] = "true"; aiSettings["AI_GRPC_PORT"] = "5900";
    aiSettings["AI_GRPC_ALLOW_DEVELOPMENT_HTTP"] = "true";
    aiSettings["DevelopmentSeed__Enabled"] = "false";
    aiSettings.Remove("AI_TENANT_SCHEMAS_MODE");
    aiSettings["AI_PLATFORM_STORAGE_ISSUER"] = platformMachine.Issuer;
    aiSettings["AI_PLATFORM_STORAGE_KEY_ID"] = platformMachine.Kid;
    aiSettings["AI_PLATFORM_STORAGE_PUBLIC_KEY_PATH"] = platformMachine.PublicPath;
    if (!aiSettings.ContainsKey("ConnectionStrings__DefaultConnection"))
    {
        // Reuse the configured local PostgreSQL login; do not create a DB or invent a password.
        var pg = new DbConnectionStringBuilder { ConnectionString = platform.Get("ConnectionStrings:DefaultConnection")! };
        var host = pg["Host"].ToString()!;
        if (host is not ("localhost" or "127.0.0.1")) throw new InvalidOperationException("Expected existing local PostgreSQL configuration.");
        var user = Uri.EscapeDataString(pg["Username"].ToString()!); var password = Uri.EscapeDataString(pg["Password"].ToString()!);
        aiSettings["ConnectionStrings__DefaultConnection"] = $"postgresql+asyncpg://{user}:{password}@{host}:{pg["Port"]}/ai_db";
    }
    // Python gRPC serves HTTP/2 cleartext on loopback in Development only. No TLS verification bypass.
    foreach (var (store, prefix) in new[] { (platform, "AiEntitlement"), (company, "AiContext"), (insights, "OwnerSync:ai-service") })
    {
        store.Set(prefix + ":BaseUrl", "http://localhost:5901/");
        store.Set(prefix + ":AllowedAuthority", "localhost:5901");
        if (prefix != "OwnerSync:ai-service")
        {
            store.Set(prefix + ":GrpcBaseUrl", "http://localhost:5900/");
            store.Set(prefix + ":AllowedGrpcAuthority", "localhost:5900");
        }
        store.Set(prefix + ":AllowLocalHttp", "true");
    }
    insights.Set("OwnerSync:AllowLocalHttp", "true");
    b2b.Set("AiMatching:BaseUrl", "http://localhost:5901/");
    b2b.Set("AiMatching:AllowedAuthority", "localhost:5901");
    b2b.Set("AiMatching:AllowLocalHttp", "true");
    platform.Set("PlatformIntegration:IamBaseUrl", "https://localhost:5100/");
    platform.Set("PlatformIntegration:BillingBaseUrl", "https://localhost:5600/");
    platform.Set("PlatformIntegration:CompanyBaseUrl", "https://localhost:5300/");
    platform.Set("PlatformIntegration:Enabled", "true");
    platform.Set("PlatformIntegration:CommunityBaseUrl", "https://localhost:5400/");
    platform.Set("PlatformIntegration:NotificationBaseUrl", "https://localhost:5700/");
    platform.Set("PlatformIntegration:AiBaseUrl", "http://localhost:5901/");
    foreach (var storage in new[] { "Community", "Company", "Notification", "Ai" })
        platform.Remove($"PlatformIntegration:{storage}Storage:Enabled");
    platform.Set("OutboxProcessor:Enabled", "true");

    ConfigureEmail(iam, "NotificationEmail", notification, "InternalEmail", "development-iam");
    ConfigureEmail(company, "NotificationMembership", notification, "CompanyInternalEmail", "development-company");
    // Community produces in-app notifications (event announcements) with its own key.
    ConfigureEmail(community, "NotificationInApp", notification, "CommunityInternalNotification", "development-community");
    if (community.Get("NotificationInApp:Credential") == company.Get("NotificationMembership:Credential") ||
        community.Get("NotificationInApp:Credential") == iam.Get("NotificationEmail:Credential"))
        throw new InvalidOperationException("Community notification credential must be distinct.");
    // Insights tells association administrators when a member becomes high engagement risk.
    ConfigureEmail(insights, "NotificationInApp", notification, "InsightsInternalNotification", "development-insights");
    // Platform's in-app notices use its machine key (trusted above for storage), with scope notification.in-app.deliver;
    // the shared delivery credential they used before is removed from both sides.
    platform.Set("NotificationSupport:BaseUrl", "https://localhost:5700/"); platform.Set("NotificationSupport:AllowedAuthority", "localhost:5700");
    foreach (var stale in new[] { "NotificationSupport:KeyId", "NotificationSupport:Credential" }) platform.Remove(stale);
    notification.RemoveSection("PlatformInternalNotification");
    ConfigureEmail(b2b, "NotificationInApp", notification, "B2BInternalNotification", "development-b2b");
    if (new[] { community.Get("NotificationInApp:Credential"), company.Get("NotificationMembership:Credential"), iam.Get("NotificationEmail:Credential") }
        .Contains(insights.Get("NotificationInApp:Credential")))
        throw new InvalidOperationException("Insights notification credential must be distinct.");
    // Rotating event venue QR (participants scan it to check in). Existing key material is preserved.
    var venueKey = community.Get("CheckIn:VenueCodeKey") ?? Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    if (Convert.FromBase64String(venueKey).Length < 32) throw new InvalidOperationException("Venue check-in key must be at least 32 bytes.");
    community.Set("CheckIn:VenueCodeKey", venueKey);
    if (iam.Get("NotificationEmail:Credential") == company.Get("NotificationMembership:Credential"))
        throw new InvalidOperationException("IAM and Company email credentials must be different.");
    iam.Set("NotificationEmail:Enabled", "true");
    iam.Set("NotificationEmail:AllowDevelopmentHttp", "true");
    iam.Set("NotificationEmail:WebBaseUrl", iam.Get("NotificationEmail:WebBaseUrl") ?? "http://localhost:5173/");
    company.Set("NotificationMembership:WebOrigin", company.Get("NotificationMembership:WebOrigin") ?? "http://localhost:5173/");
    notification.Set("InternalEmail:AllowDevelopmentLoopbackActionUrls", "true");
    notification.Set("IamIdentity:BaseUrl", "https://localhost:5100/");
    notification.Set("ReferenceSeed:Enabled", "true");
    billing.Set("PayOS:ReturnUrl", billing.Get("PayOS:ReturnUrl") ?? "http://localhost:5173/payment/return");
    billing.Set("PayOS:CancelUrl", billing.Get("PayOS:CancelUrl") ?? "http://localhost:5173/payment/cancel");
    PreserveEncryption(iam, "MfaEncryption", "ActiveKeyVersion");
    PreserveEncryption(notification, "CredentialEncryption", "CurrentKeyVersion");
    PreserveEncryption(billing, "CredentialEncryption", "CurrentKeyVersion");
    foreach (var store in new[] { iam, platform, company }) PreservePersonalData(store);

    // Cryptographic checks of every planned trust edge, before updating user-secrets.
    var edges = new List<(SigningKey Signer, SettingsStore Target, string Prefix)> {
        (platformMachine, iam, "PlatformServiceAuthentication"), (platformMachine, billing, "BillingPlatformServiceAuthentication"),
        (companyIam, iam, "CompanyServiceAuthentication"), (companyBilling, billing, "BillingServiceAuthentication"),
        (companyIam, platform, "CompanyQuotaAuthentication")
    };
    foreach (var target in storageServices) edges.Add((platformMachine, target, "PlatformServiceAuthentication"));
    foreach (var target in new[] { platform, company }) edges.Add((communityMachine, target, "CommunityLookupAuthentication"));
    edges.Add((communityMachine, billing, "BillingCommunityServiceAuthentication"));
    foreach (var target in new[] { platform, company }) edges.Add((b2bMachine, target, "B2BLookupAuthentication"));
    foreach (var target in new[] { iam, platform, company, community, b2b, billing }) edges.Add((insightsMachine, target, "InsightsReadAuthentication"));
    foreach (var (signer, target, prefix) in edges) signer.Verify(target.Get(prefix + ":PublicKeyPem")!);
    foreach (var key in aiKeys) key.Verify(File.ReadAllText(key.PublicPath));
    platformMachine.Verify(File.ReadAllText(platformMachine.PublicPath));
    foreach (var target in new[] { company, community, b2b, billing, insights })
    {
        var prefix = target == company ? "CompanyUserAuthentication" : target == community ? "Jwt" : target == b2b ? "B2BUserAuthentication"
            : target == billing ? "BillingUserAuthentication" : "InsightsUserAuthentication";
        iamSigner.Verify(target.Get(prefix + ":PublicKeyPem")!);
    }
    foreach (var store in stores.Values) store.Save();
    Files.Save(aiSettingsPath, aiSettings);
    Console.WriteLine("Development configuration saved: 8 .NET user-secrets stores; AI process configuration outside Git.");
    Console.WriteLine($"RSA verification: {edges.Count + aiKeys.Length + 1} S2S trust edges; 5 IAM static public trusts plus Platform JWKS configured.");
    Console.WriteLine("Per-association schemas: Platform trusted by Community, Company, Notification and AI to provision them.");
    Console.WriteLine("Existing key/encryption material was preserved; missing development keys were generated. No database access or schema changes.");
    Console.WriteLine("No service was started. Restart existing Development processes; use deploy/local-dev/Start-Ai.ps1 for AI.");
    return 0;
}
catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or CryptographicException
    or ArgumentException or JsonException or System.Security.SecurityException)
{
    // Never echo configuration values, key material, parser input or connection strings.
    Console.Error.WriteLine("Development bootstrap failed (" + error.GetType().Name + "). Check existing key paths, permissions and configuration. Secrets were not printed.");
    return 1;
}

static void Trust(SettingsStore store, string prefix, SigningKey signer)
{
    store.Set(prefix + ":Issuer", signer.Issuer); store.Set(prefix + ":KeyId", signer.Kid);
    store.Set(prefix + ":PublicKeyPem", signer.PublicPem);
}
static void PreserveEncryption(SettingsStore store, string section, string versionProperty)
{
    var version = store.Get(section + ":" + versionProperty);
    if (version is null)
    {
        if (store.HasPrefix(section + ":Keys:"))
            throw new InvalidOperationException("Existing encryption keys require an explicit active version.");
        version = "development-v1";
        store.Set(section + ":" + versionProperty, version);
        store.Set(section + ":Keys:" + version, Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
    }
    var key = store.Get(section + ":Keys:" + version);
    if (key is null || Convert.FromBase64String(key).Length != 32)
        throw new InvalidOperationException("Existing encryption version must have its original AES-256 key.");
}
static void PreservePersonalData(SettingsStore store)
{
    const string section = "PersonalData";
    var version = store.Get(section + ":CurrentKeyVersion");
    if (version is null)
    {
        if (store.HasPrefix(section + ":Keys:") || store.Get(section + ":IndexKey") is not null)
            throw new InvalidOperationException("Existing personal data keys require their original complete configuration.");
        version = "development-v1";
        store.Set(section + ":CurrentKeyVersion", version);
        store.Set(section + ":Keys:" + version, Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        store.Set(section + ":IndexKey", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
    }
    var key = store.Get(section + ":Keys:" + version);
    var index = store.Get(section + ":IndexKey");
    if (key is null || index is null || Convert.FromBase64String(key).Length != 32 || Convert.FromBase64String(index).Length < 32)
        throw new InvalidOperationException("Existing personal data encryption and index keys must be preserved and valid.");
}
static void ConfigureEmail(SettingsStore caller, string prefix, SettingsStore notification, string trustPrefix, string defaultKid)
{
    var kid = caller.Get(prefix + ":KeyId") ?? defaultKid;
    var credential = caller.Get(prefix + ":Credential") ?? notification.Get(trustPrefix + ":Credentials:" + kid)
        ?? Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    if (credential.Length is < 32 or > 512 || credential.Any(char.IsWhiteSpace)) throw new InvalidOperationException("Invalid email producer credential.");
    caller.Set(prefix + ":KeyId", kid); caller.Set(prefix + ":Credential", credential);
    caller.Set(prefix + ":BaseUrl", "https://localhost:5700/"); caller.Set(prefix + ":AllowedAuthority", "localhost:5700");
    notification.Set(trustPrefix + ":Credentials:" + kid, credential);
}

sealed class SettingsStore
{
    private readonly Dictionary<string, string> _defaults = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _secrets;
    private readonly string _path;
    public SettingsStore(string repo, string service, string name)
    {
        var directory = Path.Combine(repo, "services", service + "-service", "src", "BizConnect." + name + ".API");
        var project = XDocument.Load(Path.Combine(directory, "BizConnect." + name + ".API.csproj"));
        var id = project.Descendants("UserSecretsId").Single().Value;
        _path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft", "UserSecrets", id, "secrets.json");
        foreach (var file in new[] { "appsettings.json", "appsettings.Development.json" })
            foreach (var entry in Files.ReadFlat(Path.Combine(directory, file))) _defaults[entry.Key] = entry.Value;
        _secrets = Files.ReadFlat(_path);
    }
    public string? Get(string key)
    {
        var value = Environment.GetEnvironmentVariable(key.Replace(":", "__"))
            ?? (_secrets.TryGetValue(key, out var secret) ? secret : _defaults.GetValueOrDefault(key));
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }
    public void Set(string key, string value)
    {
        var environment = Environment.GetEnvironmentVariable(key.Replace(":", "__"));
        if (environment is not null && environment != value)
            throw new InvalidOperationException("A process environment override conflicts with planned Development user-secrets.");
        _secrets[key] = value;
    }
    // Settings that no longer exist (e.g. the retired shared-storage switches) are removed from user-secrets.
    public void Remove(string key) => _secrets.Remove(key);
    public void RemoveSection(string prefix)
    {
        foreach (var key in _secrets.Keys.Where(k => k.StartsWith(prefix + ":", StringComparison.OrdinalIgnoreCase)).ToArray()) _secrets.Remove(key);
    }
    public bool HasPrefix(string prefix) => _defaults.Keys.Concat(_secrets.Keys).Any(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    public void Save() => Files.Save(_path, _secrets);
}

sealed record SigningKey(string Issuer, string Kid, string PrivatePem, string PublicPem, string PublicPath)
{
    public static SigningKey Configure(SettingsStore store, string prefix, string defaultKid, string issuer, string defaultPath,
        bool pathMode, string? publicPath = null)
    {
        var configuredPath = pathMode ? store.Get(prefix + ":PrivateKeyPath") : null;
        var path = configuredPath ?? defaultPath;
        if (!Path.IsPathFullyQualified(path)) throw new InvalidOperationException("Signing key paths must be absolute.");
        var pem = pathMode ? (File.Exists(path) ? File.ReadAllText(path) : null) : store.Get(prefix + ":PrivateKeyPem");
        if (pem is null && configuredPath is not null) throw new InvalidOperationException("Configured private key file is missing.");
        if (pem is null && File.Exists(path)) pem = File.ReadAllText(path);
        publicPath ??= path + ".public.pem";
        if (pem is null && File.Exists(publicPath)) throw new InvalidOperationException("Existing public key has no private key. Refusing silent rotation.");
        using var rsa = RSA.Create(2048);
        if (pem is not null) rsa.ImportFromPem(pem);
        if (rsa.KeySize < 2048 || rsa.ExportParameters(true).D is null) throw new InvalidOperationException("Invalid signing key.");
        pem ??= rsa.ExportPkcs8PrivateKeyPem();
        var publicPem = rsa.ExportSubjectPublicKeyInfoPem();
        if (File.Exists(path))
        {
            using var persisted = RSA.Create(); persisted.ImportFromPem(File.ReadAllText(path));
            if (!persisted.ExportSubjectPublicKeyInfo().SequenceEqual(rsa.ExportSubjectPublicKeyInfo()))
                throw new InvalidOperationException("Existing private key differs from configured signing material.");
        }
        else Files.SaveText(path, pem);
        if (File.Exists(publicPath))
        {
            using var persisted = RSA.Create(); persisted.ImportFromPem(File.ReadAllText(publicPath));
            if (!persisted.ExportSubjectPublicKeyInfo().SequenceEqual(rsa.ExportSubjectPublicKeyInfo()))
                throw new InvalidOperationException("Existing public key differs from private key.");
        }
        else Files.SaveText(publicPath, publicPem);
        var kid = store.Get(prefix + ":KeyId") ?? defaultKid;
        store.Set(prefix + ":Issuer", issuer); store.Set(prefix + ":KeyId", kid);
        store.Set(prefix + (pathMode ? ":PrivateKeyPath" : ":PrivateKeyPem"), pathMode ? path : pem);
        if (prefix == "Jwt") store.Set("Jwt:PublicKeyPath", publicPath);
        return new(issuer, kid, pem, publicPem, publicPath);
    }
    public void Verify(string verificationPem)
    {
        using var signer = RSA.Create(); signer.ImportFromPem(PrivatePem);
        using var verifier = RSA.Create(); verifier.ImportFromPem(verificationPem);
        var challenge = RandomNumberGenerator.GetBytes(32);
        if (!verifier.VerifyData(challenge, signer.SignData(challenge, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1),
            HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)) throw new InvalidOperationException("RSA trust mismatch.");
    }
}

static class Files
{
    public static void ProtectDirectory(string directory)
    {
        Directory.CreateDirectory(directory);
        if (OperatingSystem.IsWindows())
        {
            using var identity = WindowsIdentity.GetCurrent();
            var acl = new DirectorySecurity(); acl.SetAccessRuleProtection(true, false);
            acl.AddAccessRule(new FileSystemAccessRule(identity.User!, FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            new DirectoryInfo(directory).SetAccessControl(acl);
        }
        else File.SetUnixFileMode(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }
    public static Dictionary<string, string> ReadFlat(string path)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(path)) return result;
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        void Flatten(JsonElement node, string prefix)
        {
            if (node.ValueKind == JsonValueKind.Object)
                foreach (var property in node.EnumerateObject()) Flatten(property.Value, prefix.Length == 0 ? property.Name : prefix + ":" + property.Name);
            else if (node.ValueKind == JsonValueKind.Array)
            { var index = 0; foreach (var child in node.EnumerateArray()) Flatten(child, prefix + ":" + index++); }
            else if (node.ValueKind != JsonValueKind.Null)
                result[prefix] = node.ValueKind == JsonValueKind.String ? node.GetString()! : node.GetRawText();
        }
        Flatten(doc.RootElement, ""); return result;
    }
    public static void Save(string path, Dictionary<string, string> values)
    {
        var content = JsonSerializer.Serialize(values, new JsonSerializerOptions { WriteIndented = true }) + Environment.NewLine;
        if (File.Exists(path) && File.ReadAllText(path) == content) return;
        ProtectDirectory(Path.GetDirectoryName(path)!);
        if (File.Exists(path)) File.Copy(path, path + ".backup-" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfffffff"), overwrite: false);
        SaveText(path, content);
    }
    public static void SaveText(string path, string content)
    {
        ProtectDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            using (var stream = new FileStream(temporary, options)) using (var writer = new StreamWriter(stream)) writer.Write(content);
            File.Move(temporary, path, overwrite: true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
