# HIS_SYSTEM 데이터베이스 ERD

`database/01_schema.sql` 기준 `HIS_SYSTEM` 데이터베이스의 13개 테이블과 외래키(FK) 관계도입니다.

```mermaid
erDiagram
    CommonCodes {
        NVARCHAR(30) GroupCode PK
        NVARCHAR(30) Code PK
        NVARCHAR(100) CodeName
        INT SortOrder
        BIT IsActive
    }

    Users {
        INT UserId PK
        NVARCHAR(50) LoginId UK
        NVARCHAR(256) PasswordHash
        NVARCHAR(50) UserName
        NVARCHAR(20) Role
        NVARCHAR(30) DeptCode
        NVARCHAR(30) LicenseNo
        BIT IsActive
        NVARCHAR(64) ActiveSessionToken
        DATETIME2 LastLoginAt
        DATETIME2 LastActiveAt
        DATETIME2 CreatedAt
    }

    DiseaseMaster {
        NVARCHAR(20) KcdCode PK
        NVARCHAR(200) NameKr
        NVARCHAR(200) NameEn
    }

    OrderMaster {
        NVARCHAR(30) OrderCode PK
        NVARCHAR(20) OrderType
        NVARCHAR(150) OrderName
        DECIMAL(12_2) UnitPrice
        BIT IsCovered
        NVARCHAR(20) Unit
        BIT IsActive
    }

    Patients {
        INT PatientId PK
        NVARCHAR(20) ChartNo UK
        NVARCHAR(50) PatientName
        DATE BirthDate
        CHAR(1) Gender
        NVARCHAR(256) SsnEncrypted
        NVARCHAR(20) SsnMasked
        NVARCHAR(20) Phone
        NVARCHAR(200) Address
        NVARCHAR(20) InsuranceType
        DATETIME2 CreatedAt
    }

    Appointments {
        INT ApptId PK
        INT PatientId FK
        INT DoctorId FK
        NVARCHAR(30) DeptCode
        DATETIME2 ApptStart
        DATETIME2 ApptEnd
        NVARCHAR(20) Status
        NVARCHAR(300) Memo
        DATETIME2 CreatedAt
    }

    Visits {
        INT VisitId PK
        INT PatientId FK
        INT DoctorId FK
        NVARCHAR(30) DeptCode
        DATE VisitDate
        NVARCHAR(20) Status
        NVARCHAR(300) ChiefMemo
        INT CreatedBy FK
        DATETIME2 CreatedAt
        DATETIME2 UpdatedAt
        ROWVERSION RowVer
    }

    MedicalRecords {
        INT RecordId PK
        INT VisitId FK "UK"
        INT DoctorId FK
        NVARCHAR(MAX) Subjective
        NVARCHAR(MAX) Objective
        NVARCHAR(MAX) Assessment
        NVARCHAR(MAX) PlanNote
        NVARCHAR(20) MainKcdCode FK
        DATETIME2 RecordedAt
    }

    VitalSigns {
        INT VitalId PK
        INT VisitId FK
        INT PatientId FK
        INT SystolicBP
        INT DiastolicBP
        INT Pulse
        DECIMAL(4_1) Temperature
        DATETIME2 MeasuredAt
    }

    Orders {
        INT OrderId PK
        INT VisitId FK
        NVARCHAR(30) OrderCode FK
        DECIMAL(10_2) Dosage
        INT Frequency
        INT Days
        NVARCHAR(20) Status
        NVARCHAR(200) ResultValue
        BIT IsAbnormal
        DATETIME2 OrderedAt
    }

    Payments {
        INT PaymentId PK
        INT VisitId FK
        DECIMAL(12_2) TotalAmount
        DECIMAL(12_2) CoveredAmount
        DECIMAL(12_2) NonCoveredAmount
        DECIMAL(12_2) PatientPaidAmount
        NVARCHAR(20) PayMethod
        INT CashierId FK
        DATETIME2 PaidAt
    }

    PaymentHistories {
        BIGINT HistoryId PK
        INT PaymentId FK
        INT VisitId FK
        INT PatientId FK
        NVARCHAR(20) ActionType
        NVARCHAR(30) ReceiptNo
        DECIMAL(12_2) TotalAmount
        DECIMAL(12_2) CoveredAmount
        DECIMAL(12_2) NonCoveredAmount
        DECIMAL(12_2) PatientPaidAmount
        NVARCHAR(20) PayMethod
        INT CashierId FK
        NVARCHAR(300) Memo
        DATETIME2 OccurredAt
    }

    AuditLogs {
        BIGINT LogId PK
        INT UserId
        NVARCHAR(50) UserName
        NVARCHAR(30) ActionType
        NVARCHAR(50) TargetModule
        INT TargetPatientId
        NVARCHAR(500) Detail
        DATETIME2 CreatedAt
    }

    Patients ||--o{ Appointments : "예약"
    Users ||--o{ Appointments : "담당의"

    Patients ||--o{ Visits : "내원접수"
    Users ||--o{ Visits : "담당의 / 접수자"

    Visits ||--o| MedicalRecords : "SOAP 진료기록"
    Users ||--o{ MedicalRecords : "작성의"
    DiseaseMaster ||--o{ MedicalRecords : "주상병"

    Visits ||--o{ VitalSigns : "내원시 측정"
    Patients ||--o{ VitalSigns : "환자 바이탈 이력"

    Visits ||--o{ Orders : "처방 발행"
    OrderMaster ||--o{ Orders : "처방/수가 마스터"

    Visits ||--o{ Payments : "수납 정산"
    Users ||--o{ Payments : "수납자"

    Payments ||--o{ PaymentHistories : "수납 이력"
    Visits ||--o{ PaymentHistories : "접수별 이력"
    Patients ||--o{ PaymentHistories : "환자별 이력"
    Users ||--o{ PaymentHistories : "수납자"
```

---

## 테이블 역할 요약

| 분류 | 테이블명 | 주요 역할 및 설계 포인트 |
| :--- | :--- | :--- |
| **기준정보** | `CommonCodes` | 진료과(`DEPT`), 보험유형(`INS`) 등 공통코드 관리 |
| | `Users` | 의사/간호사/원무/관리자 계정, `ActiveSessionToken`으로 중복 로그인 제어 |
| | `DiseaseMaster` | KCD 상병코드 마스터 |
| | `OrderMaster` | 약품(`Drug`), 검사(`Lab`), 처치(`Treat`) 단가 및 급여 여부 마스터 |
| **원무/접수** | `Patients` | 환자 마스터, 차트번호(`ChartNo`) 고유 관리 및 주민번호 마스킹(`SsnMasked`) |
| | `Appointments` | 외래 진료 예약 정보 |
| | `Visits` | 당일 외래 접수(`Wait → InCare → PayWait → Done`), `RowVer`로 낙관적 동시성 제어 |
| **진료/처방** | `MedicalRecords` | 내원(`VisitId`)당 1:1 SOAP 진료기록 및 주상병(`MainKcdCode`) |
| | `VitalSigns` | 혈압·맥박·체온 등 바이탈 사인 측정 이력 |
| | `Orders` | 약품/검사/처치 처방 오더 및 검사 결과(`ResultValue`, `IsAbnormal`) |
| **수납/이력** | `Payments` | 급여·비급여·본인부담금 수납 정산 내역 |
| | `PaymentHistories` | 영수증 번호(`ReceiptNo`) 및 수납/취소 이력 (`OccurredAt DESC` 인덱스) |
| **보안/감사** | `AuditLogs` | 로그인·로그아웃·엑셀 다운로드(사유 포함)·EMR 조회/수정 감사 이력 (이력 보존을 위해 FK 미연결) |
