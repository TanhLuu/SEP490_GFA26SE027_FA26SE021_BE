CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);

START TRANSACTION;


DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE TABLE device_token (
        device_token_id uuid NOT NULL,
        account_id uuid NOT NULL,
        platform character varying(20) NOT NULL,
        token_ciphertext bytea NOT NULL,
        token_hash bytea NOT NULL,
        status character varying(20) NOT NULL,
        last_seen_at timestamp with time zone NOT NULL,
        created_at timestamp with time zone NOT NULL,
        CONSTRAINT "PK_device_token" PRIMARY KEY (device_token_id),
        CONSTRAINT ck_device_token_platform CHECK (platform IN ('ANDROID','IOS','WEB')),
        CONSTRAINT ck_device_token_secret_storage CHECK (octet_length(token_hash) = 32 AND octet_length(token_ciphertext) >= 29),
        CONSTRAINT ck_device_token_status CHECK (status IN ('ACTIVE','INVALID','REVOKED')),
        CONSTRAINT ck_device_token_time CHECK (last_seen_at >= created_at)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE TABLE inbox_message (
        event_id uuid NOT NULL,
        event_type character varying(150) NOT NULL,
        producer_service character varying(100) NOT NULL,
        aggregate_type character varying(100),
        aggregate_id uuid,
        payload_version integer NOT NULL,
        payload jsonb NOT NULL,
        occurred_at timestamp with time zone NOT NULL,
        received_at timestamp with time zone NOT NULL,
        processed_at timestamp with time zone,
        status character varying(20) NOT NULL,
        retry_count integer NOT NULL,
        last_error text,
        CONSTRAINT "PK_inbox_message" PRIMARY KEY (event_id),
        CONSTRAINT ck_inbox_message_eventtype_text CHECK (length(btrim(event_type)) > 0),
        CONSTRAINT ck_inbox_message_payload CHECK (payload_version > 0 AND retry_count >= 0 AND jsonb_typeof(payload) = 'object'),
        CONSTRAINT ck_inbox_message_producerservice_text CHECK (length(btrim(producer_service)) > 0),
        CONSTRAINT ck_inbox_message_status CHECK (status IN ('PENDING','PROCESSED','FAILED')),
        CONSTRAINT ck_inbox_message_time CHECK (processed_at IS NULL OR processed_at >= received_at)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE TABLE notification_provider (
        notification_provider_id uuid NOT NULL,
        provider_code character varying(80) NOT NULL,
        channel character varying(20) NOT NULL,
        name character varying(150) NOT NULL,
        status character varying(20) NOT NULL,
        CONSTRAINT "PK_notification_provider" PRIMARY KEY (notification_provider_id),
        CONSTRAINT ck_notification_provider_channel CHECK (channel IN ('IN_APP','EMAIL','PUSH')),
        CONSTRAINT ck_notification_provider_delivery_channel CHECK (channel IN ('EMAIL','PUSH')),
        CONSTRAINT ck_notification_provider_name_text CHECK (length(btrim(name)) > 0),
        CONSTRAINT ck_notification_provider_providercode_text CHECK (length(btrim(provider_code)) > 0),
        CONSTRAINT ck_notification_provider_status CHECK (status IN ('ACTIVE','INACTIVE'))
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE TABLE notification_schedule (
        notification_schedule_id uuid NOT NULL,
        tenant_id uuid,
        topic_code character varying(120) NOT NULL,
        source_object_type character varying(80) NOT NULL,
        source_object_id uuid NOT NULL,
        scheduled_at timestamp with time zone NOT NULL,
        status character varying(20) NOT NULL,
        created_at timestamp with time zone NOT NULL,
        CONSTRAINT "PK_notification_schedule" PRIMARY KEY (notification_schedule_id),
        CONSTRAINT ck_notification_schedule_sourceobjecttype_text CHECK (length(btrim(source_object_type)) > 0),
        CONSTRAINT ck_notification_schedule_status CHECK (status IN ('SCHEDULED','TRIGGERED','CANCELLED')),
        CONSTRAINT ck_notification_schedule_time CHECK (scheduled_at >= created_at),
        CONSTRAINT ck_notification_schedule_topiccode_text CHECK (length(btrim(topic_code)) > 0)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE TABLE notification_topic (
        notification_topic_id uuid NOT NULL,
        code character varying(120) NOT NULL,
        name character varying(150) NOT NULL,
        is_mandatory boolean NOT NULL,
        status character varying(20) NOT NULL,
        CONSTRAINT "PK_notification_topic" PRIMARY KEY (notification_topic_id),
        CONSTRAINT ck_notification_topic_code_text CHECK (length(btrim(code)) > 0),
        CONSTRAINT ck_notification_topic_name_text CHECK (length(btrim(name)) > 0),
        CONSTRAINT ck_notification_topic_status CHECK (status IN ('ACTIVE','INACTIVE'))
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE TABLE outbox_message (
        event_id uuid NOT NULL,
        event_type character varying(150) NOT NULL,
        aggregate_type character varying(100),
        aggregate_id uuid,
        payload_version integer NOT NULL,
        payload jsonb NOT NULL,
        occurred_at timestamp with time zone NOT NULL,
        published_at timestamp with time zone,
        status character varying(20) NOT NULL,
        retry_count integer NOT NULL,
        last_error text,
        CONSTRAINT "PK_outbox_message" PRIMARY KEY (event_id),
        CONSTRAINT ck_outbox_message_eventtype_text CHECK (length(btrim(event_type)) > 0),
        CONSTRAINT ck_outbox_message_payload CHECK (payload_version > 0 AND retry_count >= 0 AND jsonb_typeof(payload) = 'object'),
        CONSTRAINT ck_outbox_message_status CHECK (status IN ('PENDING','PUBLISHED','FAILED')),
        CONSTRAINT ck_outbox_message_time CHECK (published_at IS NULL OR published_at >= occurred_at)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE TABLE email_configuration (
        email_configuration_id uuid NOT NULL,
        notification_provider_id uuid NOT NULL,
        smtp_host character varying(255) NOT NULL,
        smtp_port integer NOT NULL,
        security_mode character varying(20) NOT NULL,
        auth_type character varying(30) NOT NULL,
        username character varying(320),
        credential_ciphertext bytea,
        credential_key_version character varying(50),
        from_email character varying(320) NOT NULL,
        from_display_name character varying(150) NOT NULL,
        reply_to_email character varying(320),
        status character varying(20) NOT NULL,
        is_default boolean NOT NULL,
        created_by_account_id uuid NOT NULL,
        updated_by_account_id uuid,
        created_at timestamp with time zone NOT NULL,
        updated_at timestamp with time zone NOT NULL,
        version bigint NOT NULL DEFAULT 0,
        CONSTRAINT "PK_email_configuration" PRIMARY KEY (email_configuration_id),
        CONSTRAINT ck_email_configuration_active CHECK (status <> 'ACTIVE' OR (is_default AND (auth_type = 'NONE' OR (username IS NOT NULL AND credential_ciphertext IS NOT NULL)))),
        CONSTRAINT ck_email_configuration_auth CHECK (auth_type <> 'NONE' OR (username IS NULL AND credential_ciphertext IS NULL)),
        CONSTRAINT ck_email_configuration_auth_type CHECK (auth_type IN ('NONE','USER_PASSWORD','APP_PASSWORD','OAUTH2')),
        CONSTRAINT ck_email_configuration_credential CHECK ((credential_ciphertext IS NULL AND credential_key_version IS NULL) OR (credential_ciphertext IS NOT NULL AND octet_length(credential_ciphertext) >= 29 AND credential_key_version IS NOT NULL)),
        CONSTRAINT ck_email_configuration_fromdisplayname_text CHECK (length(btrim(from_display_name)) > 0),
        CONSTRAINT ck_email_configuration_fromemail_text CHECK (length(btrim(from_email)) > 0),
        CONSTRAINT ck_email_configuration_port CHECK (smtp_port BETWEEN 1 AND 65535),
        CONSTRAINT ck_email_configuration_security_mode CHECK (security_mode IN ('NONE','SSL_TLS','STARTTLS')),
        CONSTRAINT ck_email_configuration_smtphost_text CHECK (length(btrim(smtp_host)) > 0),
        CONSTRAINT ck_email_configuration_status CHECK (status IN ('ACTIVE','INACTIVE')),
        CONSTRAINT ck_email_configuration_version_time CHECK (version >= 0 AND updated_at >= created_at),
        CONSTRAINT "FK_email_configuration_notification_provider_notification_prov~" FOREIGN KEY (notification_provider_id) REFERENCES notification_provider (notification_provider_id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE TABLE notification (
        notification_id uuid NOT NULL,
        tenant_id uuid,
        notification_topic_id uuid NOT NULL,
        template_code character varying(120),
        title character varying(300),
        body text,
        source_service character varying(100) NOT NULL,
        source_event_id uuid,
        source_object_type character varying(80),
        source_object_id uuid,
        created_at timestamp with time zone NOT NULL,
        CONSTRAINT "PK_notification" PRIMARY KEY (notification_id),
        CONSTRAINT ck_notification_sourceservice_text CHECK (length(btrim(source_service)) > 0),
        CONSTRAINT "FK_notification_notification_topic_notification_topic_id" FOREIGN KEY (notification_topic_id) REFERENCES notification_topic (notification_topic_id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE TABLE notification_preference (
        notification_preference_id uuid NOT NULL,
        account_id uuid NOT NULL,
        notification_topic_id uuid NOT NULL,
        channel character varying(20) NOT NULL,
        is_enabled boolean NOT NULL,
        updated_at timestamp with time zone NOT NULL,
        CONSTRAINT "PK_notification_preference" PRIMARY KEY (notification_preference_id),
        CONSTRAINT ck_notification_preference_channel CHECK (channel IN ('IN_APP','EMAIL','PUSH')),
        CONSTRAINT "FK_notification_preference_notification_topic_notification_top~" FOREIGN KEY (notification_topic_id) REFERENCES notification_topic (notification_topic_id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE TABLE notification_template (
        notification_template_id uuid NOT NULL,
        notification_topic_id uuid NOT NULL,
        code character varying(120) NOT NULL,
        name character varying(150) NOT NULL,
        status character varying(20) NOT NULL,
        CONSTRAINT "PK_notification_template" PRIMARY KEY (notification_template_id),
        CONSTRAINT ck_notification_template_code_text CHECK (length(btrim(code)) > 0),
        CONSTRAINT ck_notification_template_name_text CHECK (length(btrim(name)) > 0),
        CONSTRAINT ck_notification_template_status CHECK (status IN ('ACTIVE','INACTIVE')),
        CONSTRAINT "FK_notification_template_notification_topic_notification_topic~" FOREIGN KEY (notification_topic_id) REFERENCES notification_topic (notification_topic_id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE TABLE notification_recipient (
        notification_recipient_id uuid NOT NULL,
        notification_id uuid NOT NULL,
        account_id uuid NOT NULL,
        in_app_status character varying(20) NOT NULL,
        read_at timestamp with time zone,
        created_at timestamp with time zone NOT NULL,
        CONSTRAINT "PK_notification_recipient" PRIMARY KEY (notification_recipient_id),
        CONSTRAINT ck_notification_recipient_in_app_status CHECK (in_app_status IN ('UNREAD','READ','ARCHIVED')),
        CONSTRAINT ck_notification_recipient_read_time CHECK ((read_at IS NULL OR read_at >= created_at) AND (in_app_status <> 'UNREAD' OR read_at IS NULL)),
        CONSTRAINT "FK_notification_recipient_notification_notification_id" FOREIGN KEY (notification_id) REFERENCES notification (notification_id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE TABLE notification_template_version (
        template_version_id uuid NOT NULL,
        notification_template_id uuid NOT NULL,
        version_no integer NOT NULL,
        channel character varying(20) NOT NULL,
        locale character varying(20) NOT NULL,
        subject_template text,
        body_template text NOT NULL,
        created_at timestamp with time zone NOT NULL,
        CONSTRAINT "PK_notification_template_version" PRIMARY KEY (template_version_id),
        CONSTRAINT ck_notification_template_version_body CHECK (length(btrim(body_template)) > 0),
        CONSTRAINT ck_notification_template_version_channel CHECK (channel IN ('IN_APP','EMAIL','PUSH')),
        CONSTRAINT ck_notification_template_version_locale CHECK (locale ~ '^[a-zA-Z]{2,3}(-[a-zA-Z0-9]{2,8})*$'),
        CONSTRAINT ck_notification_template_version_locale_text CHECK (length(btrim(locale)) > 0),
        CONSTRAINT ck_notification_template_version_version CHECK (version_no > 0),
        CONSTRAINT "FK_notification_template_version_notification_template_notific~" FOREIGN KEY (notification_template_id) REFERENCES notification_template (notification_template_id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE TABLE delivery_attempt (
        delivery_attempt_id uuid NOT NULL,
        notification_recipient_id uuid NOT NULL,
        channel character varying(20) NOT NULL,
        notification_provider_id uuid,
        attempt_no integer NOT NULL,
        status character varying(20) NOT NULL,
        provider_message_id character varying(180),
        error_code character varying(100),
        attempted_at timestamp with time zone NOT NULL,
        delivered_at timestamp with time zone,
        CONSTRAINT "PK_delivery_attempt" PRIMARY KEY (delivery_attempt_id),
        CONSTRAINT ck_delivery_attempt_channel CHECK (channel IN ('IN_APP','EMAIL','PUSH')),
        CONSTRAINT ck_delivery_attempt_provider CHECK ((channel = 'IN_APP' AND notification_provider_id IS NULL) OR (channel IN ('EMAIL','PUSH') AND notification_provider_id IS NOT NULL)),
        CONSTRAINT ck_delivery_attempt_sequence_time CHECK (attempt_no > 0 AND (delivered_at IS NULL OR delivered_at >= attempted_at)),
        CONSTRAINT ck_delivery_attempt_status CHECK (status IN ('PENDING','SENT','DELIVERED','FAILED','BOUNCED')),
        CONSTRAINT "FK_delivery_attempt_notification_provider_notification_provide~" FOREIGN KEY (notification_provider_id) REFERENCES notification_provider (notification_provider_id) ON DELETE RESTRICT,
        CONSTRAINT "FK_delivery_attempt_notification_recipient_notification_recipi~" FOREIGN KEY (notification_recipient_id) REFERENCES notification_recipient (notification_recipient_id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE INDEX "IX_delivery_attempt_notification_provider_id" ON delivery_attempt (notification_provider_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE UNIQUE INDEX "IX_delivery_attempt_notification_recipient_id_channel_attempt_~" ON delivery_attempt (notification_recipient_id, channel, attempt_no);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE INDEX "IX_delivery_attempt_status_attempted_at" ON delivery_attempt (status, attempted_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE INDEX "IX_device_token_account_id_status" ON device_token (account_id, status);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE UNIQUE INDEX "IX_device_token_token_hash" ON device_token (token_hash);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE INDEX "IX_email_configuration_notification_provider_id" ON email_configuration (notification_provider_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE INDEX "IX_email_configuration_status_is_default" ON email_configuration (status, is_default);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE UNIQUE INDEX ux_email_configuration_one_active ON email_configuration (status) WHERE status = 'ACTIVE';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE INDEX "IX_inbox_message_status_received_at" ON inbox_message (status, received_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE INDEX "IX_notification_notification_topic_id" ON notification (notification_topic_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE INDEX "IX_notification_source_service_source_event_id" ON notification (source_service, source_event_id) WHERE source_event_id IS NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE INDEX "IX_notification_tenant_id_created_at" ON notification (tenant_id, created_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE UNIQUE INDEX "IX_notification_preference_account_id_notification_topic_id_ch~" ON notification_preference (account_id, notification_topic_id, channel);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE INDEX "IX_notification_preference_notification_topic_id" ON notification_preference (notification_topic_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE UNIQUE INDEX "IX_notification_provider_provider_code" ON notification_provider (provider_code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE INDEX "IX_notification_recipient_account_id_in_app_status" ON notification_recipient (account_id, in_app_status);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE UNIQUE INDEX "IX_notification_recipient_notification_id_account_id" ON notification_recipient (notification_id, account_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE INDEX "IX_notification_schedule_status_scheduled_at" ON notification_schedule (status, scheduled_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE UNIQUE INDEX "IX_notification_template_code" ON notification_template (code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE INDEX "IX_notification_template_notification_topic_id" ON notification_template (notification_topic_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE UNIQUE INDEX "IX_notification_template_version_notification_template_id_vers~" ON notification_template_version (notification_template_id, version_no, channel, locale);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE UNIQUE INDEX "IX_notification_topic_code" ON notification_topic (code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE INDEX "IX_outbox_message_status_occurred_at" ON outbox_message (status, occurred_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    CREATE FUNCTION enforce_email_provider_channel() RETURNS trigger LANGUAGE plpgsql AS $$
    DECLARE provider_channel text; referenced boolean;
    BEGIN
      IF TG_TABLE_NAME = 'email_configuration' THEN
        EXECUTE format('SELECT channel FROM %I.notification_provider WHERE notification_provider_id = $1', TG_TABLE_SCHEMA)
          INTO provider_channel USING NEW.notification_provider_id;
        IF provider_channel IS NOT NULL AND provider_channel <> 'EMAIL' THEN
          RAISE EXCEPTION 'Email configuration requires EMAIL provider metadata' USING ERRCODE = '23514';
        END IF;
      ELSIF NEW.channel <> 'EMAIL' THEN
        EXECUTE format('SELECT EXISTS(SELECT 1 FROM %I.email_configuration WHERE notification_provider_id = $1)', TG_TABLE_SCHEMA)
          INTO referenced USING NEW.notification_provider_id;
        IF referenced THEN
          RAISE EXCEPTION 'Referenced EMAIL provider channel cannot change' USING ERRCODE = '23514';
        END IF;
      END IF;
      RETURN NEW;
    END $$;
    CREATE TRIGGER tr_email_provider_channel BEFORE INSERT OR UPDATE OF notification_provider_id ON email_configuration
      FOR EACH ROW EXECUTE FUNCTION enforce_email_provider_channel();
    CREATE TRIGGER tr_provider_email_channel BEFORE UPDATE OF channel ON notification_provider
      FOR EACH ROW EXECUTE FUNCTION enforce_email_provider_channel();
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002154333_InitialNotificationBaseline') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261002154333_InitialNotificationBaseline', '8.0.11');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;


DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002165520_TemplateVersionActivation') THEN
    ALTER TABLE notification_template_version ADD activated_at timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002165520_TemplateVersionActivation') THEN
    ALTER TABLE notification_template_version ADD is_active boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002165520_TemplateVersionActivation') THEN
    CREATE UNIQUE INDEX ux_template_version_active ON notification_template_version (notification_template_id, channel, locale) WHERE is_active = TRUE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002165520_TemplateVersionActivation') THEN
    ALTER TABLE notification_template_version ADD CONSTRAINT ck_notification_template_version_activation CHECK ((NOT is_active OR activated_at IS NOT NULL) AND (activated_at IS NULL OR activated_at >= created_at));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002165520_TemplateVersionActivation') THEN
    CREATE FUNCTION protect_template_version_history() RETURNS trigger LANGUAGE plpgsql AS $$
    BEGIN
      IF OLD.activated_at IS NOT NULL THEN
        IF TG_OP = 'DELETE' THEN
          RAISE EXCEPTION 'Activated template history is immutable' USING ERRCODE = '23514';
        END IF;
        IF ROW(NEW.template_version_id,NEW.notification_template_id,NEW.version_no,NEW.channel,NEW.locale,
               NEW.subject_template,NEW.body_template,NEW.created_at,NEW.activated_at)
           IS DISTINCT FROM
           ROW(OLD.template_version_id,OLD.notification_template_id,OLD.version_no,OLD.channel,OLD.locale,
               OLD.subject_template,OLD.body_template,OLD.created_at,OLD.activated_at) THEN
          RAISE EXCEPTION 'Activated template history is immutable' USING ERRCODE = '23514';
        END IF;
      END IF;
      IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
      RETURN NEW;
    END $$;
    CREATE TRIGGER tr_template_version_history BEFORE UPDATE OR DELETE ON notification_template_version
    FOR EACH ROW EXECUTE FUNCTION protect_template_version_history();
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002165520_TemplateVersionActivation') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261002165520_TemplateVersionActivation', '8.0.11');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;


DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002191226_InvitationRecipientWithoutAccount') THEN
    ALTER TABLE notification_recipient ALTER COLUMN account_id DROP NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002191226_InvitationRecipientWithoutAccount') THEN
    CREATE UNIQUE INDEX "IX_notification_recipient_notification_id" ON notification_recipient (notification_id) WHERE account_id IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261002191226_InvitationRecipientWithoutAccount') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261002191226_InvitationRecipientWithoutAccount', '8.0.11');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;


DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261010070745_RemoveTemplateLocale') THEN
    LOCK TABLE notification_template_version IN ACCESS EXCLUSIVE MODE;
    DO $$ BEGIN
      IF EXISTS (SELECT 1 FROM notification_template_version
        GROUP BY notification_template_id, channel, version_no HAVING COUNT(*) > 1) THEN
        RAISE EXCEPTION 'Cannot remove locale: duplicate template/channel/version numbers require explicit reconciliation';
      END IF;
      IF EXISTS (SELECT 1 FROM notification_template_version WHERE is_active
        GROUP BY notification_template_id, channel HAVING COUNT(*) > 1) THEN
        RAISE EXCEPTION 'Cannot remove locale: multiple active template/channel versions require explicit reconciliation';
      END IF;
    END $$;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261010070745_RemoveTemplateLocale') THEN
    CREATE OR REPLACE FUNCTION protect_template_version_history() RETURNS trigger LANGUAGE plpgsql AS $$
    BEGIN
      IF OLD.activated_at IS NOT NULL THEN
        IF TG_OP = 'DELETE' THEN
          RAISE EXCEPTION 'Activated template history is immutable' USING ERRCODE = '23514';
        END IF;
        IF ROW(NEW.template_version_id,NEW.notification_template_id,NEW.version_no,NEW.channel,
               NEW.subject_template,NEW.body_template,NEW.created_at,NEW.activated_at)
           IS DISTINCT FROM
           ROW(OLD.template_version_id,OLD.notification_template_id,OLD.version_no,OLD.channel,
               OLD.subject_template,OLD.body_template,OLD.created_at,OLD.activated_at) THEN
          RAISE EXCEPTION 'Activated template history is immutable' USING ERRCODE = '23514';
        END IF;
      END IF;
      IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
      RETURN NEW;
    END $$;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261010070745_RemoveTemplateLocale') THEN
    DROP INDEX "IX_notification_template_version_notification_template_id_vers~";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261010070745_RemoveTemplateLocale') THEN
    DROP INDEX ux_template_version_active;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261010070745_RemoveTemplateLocale') THEN
    ALTER TABLE notification_template_version DROP CONSTRAINT ck_notification_template_version_locale;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261010070745_RemoveTemplateLocale') THEN
    ALTER TABLE notification_template_version DROP CONSTRAINT ck_notification_template_version_locale_text;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261010070745_RemoveTemplateLocale') THEN
    ALTER TABLE notification_template_version DROP COLUMN locale;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261010070745_RemoveTemplateLocale') THEN
    CREATE UNIQUE INDEX "IX_notification_template_version_notification_template_id_vers~" ON notification_template_version (notification_template_id, version_no, channel);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261010070745_RemoveTemplateLocale') THEN
    CREATE UNIQUE INDEX ux_template_version_active ON notification_template_version (notification_template_id, channel) WHERE is_active = TRUE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261010070745_RemoveTemplateLocale') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261010070745_RemoveTemplateLocale', '8.0.11');
    END IF;
END $EF$;
COMMIT;

