-- 대용량 성능 및 페이징 검증용 10만 건 테스트 데이터 생성 스크립트
USE [HIS_DB];
GO
SET NOCOUNT ON;
GO

-- 1. 10만 개 숫자 시퀀스 생성용 임시 테이블 (#Nums)
IF OBJECT_ID('tempdb..#Nums') IS NOT NULL DROP TABLE #Nums;

;WITH E1(N) AS (SELECT 1 UNION ALL SELECT 1 UNION ALL SELECT 1 UNION ALL SELECT 1 UNION ALL SELECT 1
                UNION ALL SELECT 1 UNION ALL SELECT 1 UNION ALL SELECT 1 UNION ALL SELECT 1 UNION ALL SELECT 1),
      E2(N) AS (SELECT 1 FROM E1 a CROSS JOIN E1 b),
      E4(N) AS (SELECT 1 FROM E2 a CROSS JOIN E2 b),
      E6(N) AS (SELECT TOP 100000 ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS N FROM E4 a CROSS JOIN E2 b)
SELECT N INTO #Nums FROM E6;

DECLARE @doc1 INT = (SELECT TOP 1 UserId FROM dbo.Users WHERE Role = N'Doctor' ORDER BY UserId);
DECLARE @desk1 INT = (SELECT TOP 1 UserId FROM dbo.Users WHERE Role = N'Desk' ORDER BY UserId);
IF @desk1 IS NULL SET @desk1 = @doc1;

-- 2. 환자 10만 건 추가 (중복 실행 방지: T2026000001 체크)
IF NOT EXISTS (SELECT 1 FROM dbo.Patients WHERE ChartNo = N'T2026000001')
BEGIN
    INSERT INTO dbo.Patients (ChartNo, PatientName, BirthDate, Gender, SsnMasked, Phone, Address, InsuranceType)
    SELECT
        CONCAT(N'T2026', RIGHT('000000' + CAST(N AS VARCHAR(10)), 6)),
        CONCAT(
            CASE N % 10
                WHEN 0 THEN N'김' WHEN 1 THEN N'이' WHEN 2 THEN N'박' WHEN 3 THEN N'최' WHEN 4 THEN N'정'
                WHEN 5 THEN N'강' WHEN 6 THEN N'조' WHEN 7 THEN N'윤' WHEN 8 THEN N'장' ELSE N'임'
            END,
            N'테스트',
            CAST(N AS NVARCHAR(10))
        ),
        DATEADD(DAY, -(N % 20000 + 3650), CAST(SYSDATETIME() AS DATE)),
        CASE WHEN N % 2 = 0 THEN 'M' ELSE 'F' END,
        N'900101-1******',
        CONCAT(N'010-', RIGHT('0000' + CAST((N % 9000) + 1000 AS VARCHAR(4)), 4), N'-', RIGHT('0000' + CAST(N % 10000 AS VARCHAR(4)), 4)),
        N'서울시 테스트구 성능로 100',
        CASE N % 10 WHEN 0 THEN N'AID' WHEN 9 THEN N'GEN' ELSE N'NHI' END
    FROM #Nums;
END

-- 3. 과거 29일치 내원(Visits) + 수납(Payments) + 수납이력(PaymentHistories) 10만 건 추가
IF (SELECT COUNT(*) FROM dbo.PaymentHistories) < 100000
BEGIN
    DECLARE @pMin INT = (SELECT MIN(PatientId) FROM dbo.Patients WHERE ChartNo LIKE N'T2026%');
    DECLARE @pMax INT = (SELECT MAX(PatientId) FROM dbo.Patients WHERE ChartNo LIKE N'T2026%');
    DECLARE @pSpan INT = @pMax - @pMin + 1;

    DECLARE @VisitMap TABLE (VisitId INT, PatientId INT, OccurredAt DATETIME2, Seq INT);

    INSERT INTO dbo.Visits (PatientId, DoctorId, DeptCode, VisitDate, Status, ChiefMemo, CreatedBy, CreatedAt, UpdatedAt)
    OUTPUT inserted.VisitId, inserted.PatientId, inserted.CreatedAt, 0 INTO @VisitMap (VisitId, PatientId, OccurredAt, Seq)
    SELECT
        @pMin + ((N - 1) % @pSpan),
        @doc1,
        CASE N % 3 WHEN 0 THEN N'IM' WHEN 1 THEN N'OS' ELSE N'PED' END,
        DATEADD(DAY, -1 - (N % 29), CAST(SYSDATETIME() AS DATE)),
        N'Done',
        CONCAT(N'대용량 검증 내원 #', N),
        @desk1,
        DATEADD(MINUTE, -(N % 40000 + 60), SYSDATETIME()),
        DATEADD(MINUTE, -(N % 40000 + 30), SYSDATETIME())
    FROM #Nums;

    DECLARE @PayMap TABLE (PaymentId INT, VisitId INT, TotalAmount DECIMAL(12,2), CoveredAmount DECIMAL(12,2), NonCoveredAmount DECIMAL(12,2), PatientPaidAmount DECIMAL(12,2), PayMethod NVARCHAR(20), CashierId INT, PaidAt DATETIME2);

    INSERT INTO dbo.Payments (VisitId, TotalAmount, CoveredAmount, NonCoveredAmount, PatientPaidAmount, PayMethod, CashierId, PaidAt)
    OUTPUT inserted.PaymentId, inserted.VisitId, inserted.TotalAmount, inserted.CoveredAmount, inserted.NonCoveredAmount, inserted.PatientPaidAmount, inserted.PayMethod, inserted.CashierId, inserted.PaidAt
    INTO @PayMap
    SELECT
        vm.VisitId,
        CAST(25000 + (vm.VisitId % 50) * 1000 AS DECIMAL(12,2)),
        CAST(20000 + (vm.VisitId % 40) * 1000 AS DECIMAL(12,2)),
        CAST(5000 + (vm.VisitId % 10) * 1000 AS DECIMAL(12,2)),
        CAST(11000 + (vm.VisitId % 20) * 1000 AS DECIMAL(12,2)),
        CASE vm.VisitId % 3 WHEN 0 THEN N'Card' WHEN 1 THEN N'Cash' ELSE N'Transfer' END,
        @desk1,
        vm.OccurredAt
    FROM @VisitMap vm;

    INSERT INTO dbo.PaymentHistories (
        PaymentId, VisitId, PatientId, ActionType, ReceiptNo,
        TotalAmount, CoveredAmount, NonCoveredAmount, PatientPaidAmount,
        PayMethod, CashierId, Memo, OccurredAt
    )
    SELECT
        pm.PaymentId,
        pm.VisitId,
        vm.PatientId,
        N'Paid',
        CONCAT(N'RCP-', FORMAT(pm.PaidAt, 'yyyyMMdd'), N'-', RIGHT('000000' + CAST(pm.PaymentId AS VARCHAR(10)), 6)),
        pm.TotalAmount,
        pm.CoveredAmount,
        pm.NonCoveredAmount,
        pm.PatientPaidAmount,
        pm.PayMethod,
        pm.CashierId,
        N'10만건 성능 검증 테스트 수납',
        pm.PaidAt
    FROM @PayMap pm
    INNER JOIN @VisitMap vm ON pm.VisitId = vm.VisitId;
END

-- 4. 감사 로그(AuditLogs) 10만 건 추가 (최근 7일 내 분포)
IF (SELECT COUNT(*) FROM dbo.AuditLogs) < 100000
BEGIN
    INSERT INTO dbo.AuditLogs (UserId, UserName, ActionType, TargetModule, TargetPatientId, Detail, CreatedAt)
    SELECT
        @doc1,
        CASE N % 3 WHEN 0 THEN N'이진료' WHEN 1 THEN N'김원무' ELSE N'시스템관리자' END,
        CASE N % 6
            WHEN 0 THEN N'Login'
            WHEN 1 THEN N'Logout'
            WHEN 2 THEN N'Export'
            WHEN 3 THEN N'View'
            WHEN 4 THEN N'Create'
            ELSE N'Update'
        END,
        CASE N % 4 WHEN 0 THEN N'Auth' WHEN 1 THEN N'EMR' WHEN 2 THEN N'PaymentHistory' ELSE N'Reception' END,
        NULL,
        CONCAT(N'성능 검증 테스트 감사 로그 #', N),
        DATEADD(SECOND, -(N % 500000), SYSDATETIME())
    FROM #Nums;
END

DROP TABLE #Nums;

SELECT
    (SELECT COUNT(*) FROM dbo.Patients) AS PatientCount,
    (SELECT COUNT(*) FROM dbo.Visits) AS VisitCount,
    (SELECT COUNT(*) FROM dbo.PaymentHistories) AS PaymentHistoryCount,
    (SELECT COUNT(*) FROM dbo.AuditLogs) AS AuditLogCount;
GO
