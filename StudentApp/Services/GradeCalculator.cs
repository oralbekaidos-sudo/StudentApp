namespace StudentApp.Services;

public enum GradeStatus
{
    Incomplete,     // бағалар толық емес
    NotAdmitted,    // жіберу рейтингі < 50 — емтиханға жіберілмеді
    ExamFailed,     // емтихан < 50
    Passed
}

public sealed record GradeResult(
    double? AdmissionRating, double? Final, string Letter, double? Points, GradeStatus Status)
{
    public bool IsComplete => Status != GradeStatus.Incomplete;

    public string StatusText => Status switch
    {
        GradeStatus.Incomplete => "Толық емес",
        GradeStatus.NotAdmitted => "Емтиханға жіберілмеді",
        GradeStatus.ExamFailed => "Емтихан тапсырылмады",
        _ => "Өтті"
    };
}

/// <summary>
/// Қазақстандағы кредиттік оқыту жүйесі бойынша қорытынды баға:
/// жіберу рейтингі (ЖР) = (РК1 + РК2) / 2; қорытынды = ЖР × 0.6 + Емтихан × 0.4.
/// ЖР &lt; 50 болса студент емтиханға жіберілмейді, емтихан &lt; 50 болса пән тапсырылмады (F).
/// </summary>
public static class GradeCalculator
{
    public const int PassThreshold = 50;
    public const double RatingWeight = 0.6;
    public const double ExamWeight = 0.4;

    // (төменгі шек, әріп, GPA балы) — жоғарыдан төмен қарай
    private static readonly (int Min, string Letter, double Points)[] Scale =
    {
        (95, "A", 4.0), (90, "A-", 3.67), (85, "B+", 3.33), (80, "B", 3.0), (75, "B-", 2.67),
        (70, "C+", 2.33), (65, "C", 2.0), (60, "C-", 1.67), (55, "D+", 1.33), (50, "D", 1.0), (0, "F", 0.0)
    };

    public static GradeResult Calculate(int? rk1, int? rk2, int? exam)
    {
        if (rk1 is null || rk2 is null)
            return new GradeResult(null, null, "—", null, GradeStatus.Incomplete);

        var admission = (rk1.Value + rk2.Value) / 2.0;
        if (admission < PassThreshold)
            return new GradeResult(admission, Math.Round(admission * RatingWeight, 1), "F", 0.0, GradeStatus.NotAdmitted);

        if (exam is null)
            return new GradeResult(admission, null, "—", null, GradeStatus.Incomplete);

        var final = Math.Round(admission * RatingWeight + exam.Value * ExamWeight, 1);
        if (exam.Value < PassThreshold)
            return new GradeResult(admission, final, "F", 0.0, GradeStatus.ExamFailed);

        var (letter, points) = ToLetter(final);
        return new GradeResult(admission, final, letter, points, points > 0 ? GradeStatus.Passed : GradeStatus.ExamFailed);
    }

    public static (string Letter, double Points) ToLetter(double score)
    {
        var rounded = (int)Math.Round(score, MidpointRounding.AwayFromZero);
        foreach (var (min, letter, points) in Scale)
            if (rounded >= min) return (letter, points);
        return ("F", 0.0);
    }

    /// <summary>Кредитпен өлшенген GPA (4.0 шкаласы). Аяқталған пән жоқ болса null.</summary>
    public static double? Gpa(IEnumerable<(GradeResult Result, int Credits)> items)
    {
        double sum = 0; int credits = 0;
        foreach (var (result, c) in items)
        {
            if (!result.IsComplete || result.Points is null) continue;
            sum += result.Points.Value * c;
            credits += c;
        }
        return credits == 0 ? null : Math.Round(sum / credits, 2);
    }
}
