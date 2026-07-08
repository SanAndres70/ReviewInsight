using Microsoft.ML.Data;

namespace ReviewInsight.Infrastructure.Models.ML;
public class SentimentPrediction
{
    [ColumnName("PredictedLabel")]
    public bool Prediction { get; set; }

    public float Probability { get; set; }
    public float Score { get; set; }
}