namespace ReviewAnalysis.Application.Reports;

public static class ReportDefaults
{
    /// <summary>
    /// The model was trained and measured only on reviews with one to three stars. In happy reviews it mistakes
    /// praise for complaints, for example "I saved so much money" for a pricing problem.
    /// </summary>
    public const int MaxRating = 3;
}
