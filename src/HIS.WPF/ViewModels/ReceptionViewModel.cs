using System.Collections.ObjectModel;
using System.Globalization;
using DevExpress.Mvvm;
using HIS.Core.Entities;
using HIS.Services;

namespace HIS.WPF.ViewModels;

public record GenderOption(string Code, string Label);

/// <summary>
/// 1. 외래 접수 / 원무 탭 ViewModel
/// </summary>
public class ReceptionViewModel : ViewModelBase
{
    private readonly ReceptionService _reception;

    public IReadOnlyList<string> SearchFields { get; } = ["전체", "성명", "생년월일", "연락처", "차트번호"];

    public string SelectedSearchField
    {
        get => GetValue<string>();
        set => SetValue(value, OnSelectedSearchFieldChanged);
    }

    public string SearchToolTip
    {
        get => GetValue<string>();
        set => SetValue(value);
    }

    public string PatientKeyword
    {
        get => GetValue<string>();
        set => SetValue(value);
    }

    public ObservableCollection<Patient> Patients { get; } = [];

    public Patient? SelectedPatient
    {
        get => GetValue<Patient?>();
        set => SetValue(value);
    }

    public ObservableCollection<User> Doctors { get; } = [];

    public User? SelectedDoctor
    {
        get => GetValue<User?>();
        set => SetValue(value);
    }

    public IReadOnlyList<GenderOption> GenderOptions { get; } =
    [
        new("M", "남 (M)"),
        new("F", "여 (F)")
    ];

    public string NewPatientName { get => GetValue<string>(); set => SetValue(value); }
    public DateTime? NewPatientBirth { get => GetValue<DateTime?>(); set => SetValue(value); }
    public string NewPatientGender { get => GetValue<string>(); set => SetValue(value); }
    public string NewPatientSsn { get => GetValue<string>(); set => SetValue(value, OnNewPatientSsnChanged); }
    public string NewPatientPhone { get => GetValue<string>(); set => SetValue(value); }
    public string ChiefMemo { get => GetValue<string>(); set => SetValue(value); }

    public ObservableCollection<Visit> TodayVisits { get; } = [];

    public AsyncCommand SearchPatientsCommand { get; }
    public AsyncCommand RegisterPatientCommand { get; }
    public AsyncCommand CreateVisitCommand { get; }

    public event Action<string>? StatusMessageChanged;
    public event Func<Task>? DataChanged;

    public ReceptionViewModel(ReceptionService reception)
    {
        _reception = reception;

        NewPatientBirth = null;
        NewPatientGender = "M";
        SelectedSearchField = "전체";
        UpdateSearchToolTip();

        SearchPatientsCommand = new AsyncCommand(SearchPatientsAsync);
        RegisterPatientCommand = new AsyncCommand(RegisterPatientAsync);
        CreateVisitCommand = new AsyncCommand(CreateVisitAsync);
    }

    private void OnSelectedSearchFieldChanged()
    {
        PatientKeyword = string.Empty;
        UpdateSearchToolTip();
    }

    private void OnNewPatientSsnChanged()
    {
        var digits = string.IsNullOrWhiteSpace(NewPatientSsn)
            ? string.Empty
            : new string(NewPatientSsn.Where(char.IsDigit).ToArray());

        if (digits.Length < 6)
        {
            NewPatientBirth = null;
            return;
        }

        if (!int.TryParse(digits[..2], out var yy)) return;

        int century = 1900;
        if (digits.Length >= 7)
        {
            century = digits[6] switch
            {
                '3' or '4' or '7' or '8' => 2000,
                '9' or '0' => 1800,
                _ => 1900
            };

            NewPatientGender = digits[6] switch
            {
                '1' or '3' or '5' or '7' or '9' => "M",
                '2' or '4' or '6' or '8' or '0' => "F",
                _ => NewPatientGender
            };
        }
        else if (yy <= DateTime.Today.Year % 100)
        {
            century = 2000;
        }

        var yyyymmdd = $"{century + yy:D4}{digits[2..6]}";
        if (DateTime.TryParseExact(yyyymmdd, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var birth))
        {
            NewPatientBirth = birth;
            RaisePropertyChanged(nameof(NewPatientBirth));
        }
    }

    private void UpdateSearchToolTip()
    {
        SearchToolTip = SelectedSearchField switch
        {
            "성명" => "환자 성명을 입력하세요. (예: 홍길동)",
            "생년월일" => "생년월일을 입력하세요. (예: 1985-03-15 또는 19850315)",
            "연락처" => "연락처를 입력하세요. (예: 010-1234-5678 또는 5678)",
            "차트번호" => "차트번호 앞자리를 입력하세요. (예: P2026 또는 T2026)",
            _ => "차트번호, 성명, 생년월일, 연락처 중 하나로 검색하세요."
        };
    }

    public async Task LoadInitialAsync()
    {
        await SearchPatientsAsync();

        Doctors.Clear();
        foreach (var d in await _reception.GetDoctorsAsync())
            Doctors.Add(d);
        SelectedDoctor ??= Doctors.FirstOrDefault();
    }

    public void UpdateTodayVisits(IEnumerable<Visit> visits)
    {
        TodayVisits.Clear();
        foreach (var v in visits)
            TodayVisits.Add(v);
    }

    private async Task SearchPatientsAsync()
    {
        Patients.Clear();
        foreach (var p in await _reception.SearchPatientsAsync(PatientKeyword ?? string.Empty, SelectedSearchField))
            Patients.Add(p);
    }

    private async Task RegisterPatientAsync()
    {
        if (string.IsNullOrWhiteSpace(NewPatientName))
        {
            StatusMessageChanged?.Invoke("환자 성명을 입력하세요.");
            return;
        }

        var patient = new Patient
        {
            PatientName = NewPatientName.Trim(),
            BirthDate = NewPatientBirth ?? new DateTime(1990, 1, 1),
            Gender = NewPatientGender,
            Phone = NewPatientPhone,
            InsuranceType = "NHI"
        };
        await _reception.RegisterPatientAsync(patient, NewPatientSsn);
        NewPatientName = string.Empty;
        NewPatientSsn = string.Empty;
        NewPatientBirth = null;
        NewPatientGender = "M";
        NewPatientPhone = string.Empty;

        await SearchPatientsAsync();
        if (DataChanged is not null) await DataChanged.Invoke();
        StatusMessageChanged?.Invoke($"신환 등록 완료: {patient.PatientName} ({patient.ChartNo})");
    }

    private async Task CreateVisitAsync()
    {
        if (SelectedPatient is null || SelectedDoctor is null)
        {
            StatusMessageChanged?.Invoke("환자와 담당 의사를 선택하세요.");
            return;
        }

        await _reception.CreateVisitAsync(
            SelectedPatient.PatientId,
            SelectedDoctor.UserId,
            SelectedDoctor.DeptCode ?? "IM",
            ChiefMemo);

        ChiefMemo = string.Empty;
        if (DataChanged is not null) await DataChanged.Invoke();
        StatusMessageChanged?.Invoke($"{SelectedPatient.PatientName}님 외래 접수 완료");
    }
}
