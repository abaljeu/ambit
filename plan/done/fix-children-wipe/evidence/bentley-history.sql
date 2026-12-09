-- bentley-history.sql: Q19 of event-log-queries.sql, standalone for psql.
-- Full event history for the Directory bentley (7552d913-8c7d-4d46-91b7-67d3a1297651),
-- under companies in life. READ ONLY: every statement is a SELECT inside a READ ONLY
-- transaction, and the transaction ends in ROLLBACK. Nothing writes.
-- The bentley id is written inline, so this file needs no psql variable.
-- Schema: events(event_id INT PK, payload TEXT, recorded_at TIMESTAMPTZ), nodes, node_children
-- (see the header of event-log-queries.sql). payload is cast to jsonb only for rows whose
-- payload contains the bentley id (payload LIKE '%<uuid>%').
--
-- Result sets, in order:
--   Q19a  every event whose payload mentions bentley's id, with the old/new child counts of
--         a Replace whose parentId is bentley.
--   Q19b  the full payload (jsonb_pretty) of event 28648, and of every Q19a event that has a
--         Replace on bentley or removes bentley from a list.
--   Q19c  bentley's current nodes row, then its node_children rows (as child and as parent).

BEGIN TRANSACTION READ ONLY;
SET LOCAL TIME ZONE 'America/Toronto';

-- Q19. Full event history for the Directory bentley (7552d913-8c7d-4d46-91b7-67d3a1297651),
-- under companies in life. Modeled on Q11, with the id written inline (no psql variable).
-- The same three result sets are in bentley-history.sql, which Alan can run alone.
-- Every event is found by payload LIKE '%<uuid>%' before any jsonb work, so the scan is cheap.
-- Q19a. Every event whose payload mentions bentley's id: as nodeId, as parentId, or inside
--   oldChildren/newChildren. bentley_old_n / bentley_new_n are the child counts of a Replace
--   whose parentId is bentley (empty when the event has no such Replace).
WITH bentley_events AS MATERIALIZED (
  SELECT event_id, recorded_at, payload::jsonb AS p
  FROM events
  WHERE payload LIKE '%7552d913-8c7d-4d46-91b7-67d3a1297651%'
),
ops AS (
  SELECT b.event_id, op
  FROM bentley_events b
  CROSS JOIN LATERAL jsonb_array_elements(
    CASE WHEN jsonb_typeof(b.p#>'{body,order,ops}') = 'array'
         THEN b.p#>'{body,order,ops}' ELSE '[]'::jsonb END) op
)
SELECT b.event_id, b.recorded_at,
       b.p->'authority'            AS authority,
       b.p->>'commandName'         AS command,
       b.p#>>'{body,kind}'         AS body_kind,
       b.p#>>'{body,notice}'       AS notice,
       b.p#>>'{body,order,kind}'   AS order_kind,
       (SELECT string_agg(jsonb_array_length(COALESCE(o.op->'oldChildren','[]'::jsonb))::text, ',')
          FROM ops o WHERE o.event_id = b.event_id AND o.op->>'type' = 'Replace'
           AND o.op->>'parentId' = '7552d913-8c7d-4d46-91b7-67d3a1297651') AS bentley_old_n,
       (SELECT string_agg(jsonb_array_length(COALESCE(o.op->'newChildren','[]'::jsonb))::text, ',')
          FROM ops o WHERE o.event_id = b.event_id AND o.op->>'type' = 'Replace'
           AND o.op->>'parentId' = '7552d913-8c7d-4d46-91b7-67d3a1297651') AS bentley_new_n
FROM bentley_events b
ORDER BY b.event_id;

-- Q19b. Full, untruncated payload of event 28648, plus every event from Q19a that has a
--   Replace whose parentId is bentley, or a Replace that removes bentley from a list
--   (bentley is in oldChildren and not in newChildren). why says which of these applies.
--   payload_pretty is jsonb_pretty of the whole payload.
WITH bentley_events AS MATERIALIZED (
  SELECT event_id, recorded_at, payload::jsonb AS p
  FROM events
  WHERE payload LIKE '%7552d913-8c7d-4d46-91b7-67d3a1297651%'
),
candidates AS (
  SELECT event_id, recorded_at, p FROM bentley_events
  UNION
  SELECT event_id, recorded_at, payload::jsonb FROM events WHERE event_id = 28648
),
ops AS (
  SELECT c.event_id, op
  FROM candidates c
  CROSS JOIN LATERAL jsonb_array_elements(
    CASE WHEN jsonb_typeof(c.p#>'{body,order,ops}') = 'array'
         THEN c.p#>'{body,order,ops}' ELSE '[]'::jsonb END) op
  WHERE op->>'type' = 'Replace'
),
flags AS (
  SELECT o.event_id,
         bool_or(o.op->>'parentId' = '7552d913-8c7d-4d46-91b7-67d3a1297651') AS replace_on_bentley,
         bool_or(
           EXISTS (SELECT 1 FROM jsonb_array_elements(COALESCE(o.op->'oldChildren','[]'::jsonb)) oc
                   WHERE oc->>'id' = '7552d913-8c7d-4d46-91b7-67d3a1297651')
           AND NOT EXISTS (SELECT 1 FROM jsonb_array_elements(COALESCE(o.op->'newChildren','[]'::jsonb)) nc
                   WHERE nc->>'id' = '7552d913-8c7d-4d46-91b7-67d3a1297651')) AS removes_bentley
  FROM ops o
  GROUP BY o.event_id
)
SELECT c.event_id, c.recorded_at,
       concat_ws(', ',
         CASE WHEN c.event_id = 28648 THEN 'event 28648' END,
         CASE WHEN f.replace_on_bentley THEN 'Replace on bentley' END,
         CASE WHEN f.removes_bentley THEN 'removes bentley from a list' END) AS why,
       jsonb_pretty(c.p) AS payload_pretty
FROM candidates c
LEFT JOIN flags f ON f.event_id = c.event_id
WHERE c.event_id = 28648 OR f.replace_on_bentley OR f.removes_bentley
ORDER BY c.event_id;

-- Q19c. bentley's current nodes row, then its node_children rows: the rows where bentley is
--   the child (its parents) and the rows where bentley is the parent (its children).
SELECT * FROM nodes WHERE id = '7552d913-8c7d-4d46-91b7-67d3a1297651';

SELECT CASE WHEN c.child_id = '7552d913-8c7d-4d46-91b7-67d3a1297651'
            THEN 'bentley is the child' ELSE 'bentley is the parent' END AS row_kind,
       c.parent_id, pn.name AS parent_name, pn.kind AS parent_kind,
       c.ordinal, c.ownership,
       c.child_id, cn.name AS child_name, cn.kind AS child_kind, cn.document_state AS child_state
FROM node_children c
LEFT JOIN nodes pn ON pn.id = c.parent_id
LEFT JOIN nodes cn ON cn.id = c.child_id
WHERE c.child_id = '7552d913-8c7d-4d46-91b7-67d3a1297651'
   OR c.parent_id = '7552d913-8c7d-4d46-91b7-67d3a1297651'
ORDER BY row_kind, c.ordinal;

ROLLBACK;
