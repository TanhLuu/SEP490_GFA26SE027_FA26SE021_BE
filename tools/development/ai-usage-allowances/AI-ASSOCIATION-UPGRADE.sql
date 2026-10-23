-- REVIEW ONLY. NOT APPLIED.
-- Apply separately within each approved READY association schema.
-- schema: t_0ea7a5f038bf498e85b27df466cbea8b
-- schema: t_3e8cee3b8ca94c5f8d708b1458e823bc
-- schema: t_4e397744db2c488da270ad33e23740b2
-- schema: t_b40289785aa95815b9eab247f4d583f3
DROP TABLE IF EXISTS ai_token_budget_reservations;

DROP TABLE IF EXISTS ai_token_usage_periods;

ALTER TABLE ai_executions DROP CONSTRAINT IF EXISTS ck_ai_executions_input_tokens;

ALTER TABLE ai_executions DROP CONSTRAINT IF EXISTS ck_ai_executions_output_tokens;

ALTER TABLE ai_executions DROP CONSTRAINT IF EXISTS ck_ai_executions_total_tokens;

ALTER TABLE ai_executions DROP COLUMN IF EXISTS input_tokens;

ALTER TABLE ai_executions DROP COLUMN IF EXISTS output_tokens;

ALTER TABLE ai_executions DROP COLUMN IF EXISTS total_tokens;

