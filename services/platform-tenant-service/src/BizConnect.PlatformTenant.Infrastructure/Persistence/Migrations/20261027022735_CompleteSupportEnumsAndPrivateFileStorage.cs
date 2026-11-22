using Microsoft.EntityFrameworkCore.Migrations;
#nullable disable
namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations;

// Preparation SQL + the explicit private-files copy/verify command must precede this migration on nonempty databases.
public partial class CompleteSupportEnumsAndPrivateFileStorage : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
                LOCK TABLE tenant_change_attachments IN ACCESS EXCLUSIVE MODE;
                ALTER TABLE tenant_change_attachments ADD COLUMN IF NOT EXISTS object_key varchar(150), ADD COLUMN IF NOT EXISTS checksum_sha256 varchar(64), ADD COLUMN IF NOT EXISTS size integer;
                DO $$ BEGIN
                  IF EXISTS (SELECT 1 FROM tenant_change_attachments WHERE object_key IS NULL OR checksum_sha256 IS NULL OR size IS NULL
                      OR size <> octet_length(content) OR checksum_sha256 <> encode(sha256(content),'hex')) THEN
                    RAISE EXCEPTION 'Private file cutover incomplete for tenant_change_attachments: copy and verify every object before dropping content';
                  END IF;
                END $$;
                ALTER TABLE tenant_change_attachments ALTER COLUMN object_key SET NOT NULL, ALTER COLUMN checksum_sha256 SET NOT NULL, ALTER COLUMN size SET NOT NULL;
                ALTER TABLE tenant_change_attachments DROP CONSTRAINT ck_tenant_change_attachment_size;
                ALTER TABLE tenant_change_attachments DROP COLUMN content;
                ALTER TABLE tenant_change_attachments ADD CONSTRAINT ck_tenant_change_attachment_size CHECK(size BETWEEN 12 AND 5242880 AND length(object_key) BETWEEN 1 AND 150 AND length(checksum_sha256) = 64 AND checksum_sha256 = lower(checksum_sha256));
                
                LOCK TABLE support_attachments IN ACCESS EXCLUSIVE MODE;
                ALTER TABLE support_attachments ADD COLUMN IF NOT EXISTS object_key varchar(150), ADD COLUMN IF NOT EXISTS checksum_sha256 varchar(64), ADD COLUMN IF NOT EXISTS size integer;
                DO $$ BEGIN
                  IF EXISTS (SELECT 1 FROM support_attachments WHERE object_key IS NULL OR checksum_sha256 IS NULL OR size IS NULL
                      OR size <> octet_length(content) OR checksum_sha256 <> encode(sha256(content),'hex')) THEN
                    RAISE EXCEPTION 'Private file cutover incomplete for support_attachments: copy and verify every object before dropping content';
                  END IF;
                END $$;
                ALTER TABLE support_attachments ALTER COLUMN object_key SET NOT NULL, ALTER COLUMN checksum_sha256 SET NOT NULL, ALTER COLUMN size SET NOT NULL;
                ALTER TABLE support_attachments DROP CONSTRAINT ck_support_attachment_size;
                ALTER TABLE support_attachments DROP COLUMN content;
                ALTER TABLE support_attachments ADD CONSTRAINT ck_support_attachment_size CHECK(size BETWEEN 12 AND 2097152 AND length(object_key) BETWEEN 1 AND 150 AND length(checksum_sha256) = 64 AND checksum_sha256 = lower(checksum_sha256));
                DO $$ BEGIN
                 IF EXISTS(SELECT 1 FROM support_attachments a JOIN support_messages m ON m.message_id=a.message_id WHERE m.kind IN ('LEGACY_ACCESS','LEGACY_METADATA')) THEN
                  RAISE EXCEPTION 'Legacy support notes still own attachments; stop and review them before deletion';
                 END IF;
                END $$;
                DELETE FROM support_messages WHERE kind IN ('LEGACY_ACCESS','LEGACY_METADATA');
                ALTER TABLE support_messages ADD CONSTRAINT ck_support_messages_kind_enum CHECK(kind IN ('CREATED','REPLY','RESOLVE','REOPEN','REMINDER','AUTO_CLOSED'));
                """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
                ALTER TABLE support_messages DROP CONSTRAINT ck_support_messages_kind_enum;
                DO $$ BEGIN
                 IF EXISTS(SELECT 1 FROM tenant_change_attachments) THEN RAISE EXCEPTION 'Private files exist in tenant_change_attachments; restore bytes from verified object storage before downgrading'; END IF;
                END $$;
                ALTER TABLE tenant_change_attachments DROP CONSTRAINT ck_tenant_change_attachment_size;
                ALTER TABLE tenant_change_attachments DROP COLUMN object_key, DROP COLUMN checksum_sha256, DROP COLUMN size;
                ALTER TABLE tenant_change_attachments ADD COLUMN content bytea NOT NULL;
                ALTER TABLE tenant_change_attachments ADD CONSTRAINT ck_tenant_change_attachment_size CHECK(octet_length(content) BETWEEN 12 AND 5242880);
                
                DO $$ BEGIN
                 IF EXISTS(SELECT 1 FROM support_attachments) THEN RAISE EXCEPTION 'Private files exist in support_attachments; restore bytes from verified object storage before downgrading'; END IF;
                END $$;
                ALTER TABLE support_attachments DROP CONSTRAINT ck_support_attachment_size;
                ALTER TABLE support_attachments DROP COLUMN object_key, DROP COLUMN checksum_sha256, DROP COLUMN size;
                ALTER TABLE support_attachments ADD COLUMN content bytea NOT NULL;
                ALTER TABLE support_attachments ADD CONSTRAINT ck_support_attachment_size CHECK(octet_length(content) BETWEEN 12 AND 2097152);
                """);
}
