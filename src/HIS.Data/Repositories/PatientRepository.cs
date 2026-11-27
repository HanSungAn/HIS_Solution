using System.Globalization;
using Dapper;
using HIS.Core.Entities;

namespace HIS.Data.Repositories;

/// <summary>
/// 환자 마스터(dbo.Patients) 조회 및 등록을 담당하는 Repository
/// </summary>
public class PatientRepository(IDbConnectionFactory dbFactory)
{
    /// <summary>
    /// 선택된 검색 조건(전체/성명/생년월일/연락처/차트번호)에 따라 환자를 검색합니다. (최대 50건)
    /// </summary>
    public async Task<IEnumerable<Patient>> SearchAsync(string keyword, string searchField = "전체")
    {
        using var conn = dbFactory.CreateConnection();
        var trimmed = keyword?.Trim() ?? string.Empty;

        if (string.IsNullOrEmpty(trimmed))
        {
            const string recentSql = """
                SELECT TOP 50 PatientId, ChartNo, PatientName, BirthDate, Gender, SsnMasked, Phone, Address, InsuranceType
                FROM dbo.Patients
                ORDER BY PatientId DESC
                """;
            return await conn.QueryAsync<Patient>(recentSql);
        }

        DateTime? exactBirthDate = DateTime.TryParseExact(
            trimmed,
            ["yyyy-MM-dd", "yyyyMMdd", "yyyy.MM.dd", "yyyy/MM/dd"],
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var parsedDate)
            ? parsedDate.Date
            : null;

        var digitsOnly = new string(trimmed.Where(char.IsDigit).ToArray());
        var digitsKw = string.IsNullOrEmpty(digitsOnly) ? null : $"%{digitsOnly}%";

        var whereClause = searchField switch
        {
            "차트번호" => "ChartNo LIKE @PrefixKw",
            "성명" => "PatientName LIKE @Kw",
            "생년월일" => """
                (@ExactBirthDate IS NOT NULL AND BirthDate = @ExactBirthDate)
                OR (@ExactBirthDate IS NULL AND CONVERT(VARCHAR(10), BirthDate, 23) LIKE @Kw)
                OR (@ExactBirthDate IS NULL AND @DigitsKw IS NOT NULL AND REPLACE(CONVERT(VARCHAR(10), BirthDate, 23), '-', '') LIKE @DigitsKw)
                """,
            "연락처" => """
                Phone LIKE @Kw
                OR (@DigitsKw IS NOT NULL AND REPLACE(Phone, '-', '') LIKE @DigitsKw)
                """,
            _ => """
                ChartNo LIKE @PrefixKw
                OR PatientName LIKE @Kw
                OR (@ExactBirthDate IS NOT NULL AND BirthDate = @ExactBirthDate)
                OR (@ExactBirthDate IS NULL AND CONVERT(VARCHAR(10), BirthDate, 23) LIKE @Kw)
                OR (@ExactBirthDate IS NULL AND @DigitsKw IS NOT NULL AND REPLACE(CONVERT(VARCHAR(10), BirthDate, 23), '-', '') LIKE @DigitsKw)
                OR Phone LIKE @Kw
                OR (@DigitsKw IS NOT NULL AND REPLACE(Phone, '-', '') LIKE @DigitsKw)
                """
        };

        var sql = $"""
            SELECT TOP 50 PatientId, ChartNo, PatientName, BirthDate, Gender, SsnMasked, Phone, Address, InsuranceType
            FROM dbo.Patients
            WHERE {whereClause}
            ORDER BY PatientId DESC
            """;

        return await conn.QueryAsync<Patient>(sql, new
        {
            PrefixKw = $"{trimmed}%",
            Kw = $"%{trimmed}%",
            ExactBirthDate = exactBirthDate,
            DigitsKw = digitsKw
        });
    }

    public async Task<int> InsertAsync(Patient patient)
    {
        using var conn = dbFactory.CreateConnection();
        const string sql = """
            INSERT INTO dbo.Patients (ChartNo, PatientName, BirthDate, Gender, SsnEncrypted, SsnMasked, Phone, Address, InsuranceType)
            OUTPUT INSERTED.PatientId
            VALUES (@ChartNo, @PatientName, @BirthDate, @Gender, @SsnEncrypted, @SsnMasked, @Phone, @Address, @InsuranceType)
            """;
        return await conn.ExecuteScalarAsync<int>(sql, patient);
    }

    public async Task<string> GenerateNextChartNoAsync()
    {
        using var conn = dbFactory.CreateConnection();
        var count = await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) + 1 FROM dbo.Patients");
        return $"P{DateTime.Now:yyyy}{count:D4}";
    }
}
