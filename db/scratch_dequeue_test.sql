-- SCRATCH / DEV ONLY: not part of setup.
-- Seeds 3 jobs, then claims one as 'worker-A' using the same dequeue statement the app uses.
-- Leaves one job in Processing, locked by worker-A. Run db/001__jobs.sql first.
USE Conveyor;
GO

INSERT dbo.Jobs (JobType, Payload)
VALUES ('Echo','{"n":1}'),('Echo','{"n":2}'),('Echo','{"n":3}');

BEGIN TRAN;
WITH next AS (
    SELECT TOP (1) *
    FROM dbo.Jobs WITH (UPDLOCK, READPAST, ROWLOCK)
    WHERE Status = 'Queued' AND RunAfter <= SYSUTCDATETIME()
    ORDER BY Priority DESC, Id
)
UPDATE next
SET Status = 'Processing', LockedBy = 'worker-A',
    LockedAt = SYSUTCDATETIME(), Attempts = Attempts + 1
OUTPUT inserted.Id, inserted.JobType, inserted.Payload
COMMIT;
