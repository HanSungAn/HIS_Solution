using HIS.Core.Entities;

namespace HIS.Core.Common;

/// <summary>
/// DB 페이징 조회 결과를 담는 공통 레코드
/// </summary>
public record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount);

/// <summary>
/// 수납 이력 페이징 조회 + 전체 필터 조건 기준 합계 요약 결과
/// </summary>
public record PaymentHistoryPageResult(
    IReadOnlyList<PaymentHistory> Items,
    int TotalCount,
    decimal SumTotalAmount,
    decimal SumCoveredAmount,
    decimal SumNonCoveredAmount,
    decimal SumPatientPaidAmount);
