# ENGAGEMENT export

ENGAGEMENT uses the latest authoritative EngagementRiskProjection. Its availability is LATEST_AI_PROJECTION, not OBSERVED_DATA. The export worker accepts this result only for ENGAGEMENT with actual rows. Empty projections and genuine renderer/storage failures remain FAILED; no placeholder file or fake READY is produced.

The existing asynchronous queue, worker, requester/tenant authorization, checksum, expiry and download contracts remain. CSV, XLSX and PDF use the same report rows. Export columns are Metric, Value, Unit, Currency, DimensionType, DimensionId, Dimension, Semantics, CapturedAt. DimensionId identifies the company projection without an unauthorized Company/profile join. The projection retains latest-value semantics rather than implying period activity or a historical score series.

No schema, migration, new report endpoint or AI scoring behavior is changed. Tests cover three real formats for MEMBERSHIP and ENGAGEMENT, missing projection, storage failure, scope/requester checks and expiry. The browser no longer tells users that ENGAGEMENT export is unsupported.
