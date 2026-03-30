using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ToroTech.Core.Domain;

namespace ToroTech.Core.Application
{
    /// <summary>
    /// AI inference contract. Implemented by AINAVI-AI-Pack.
    /// </summary>
    public interface IAiInferencePort : IDeviceConnection
    {
        Task<Result<PredictionResult>> PredictAsync(byte[] imageData, string modelId, CancellationToken ct = default);
        Task<Result<IReadOnlyList<string>>> GetAvailableModelsAsync(CancellationToken ct = default);
    }

    public class PredictionResult
    {
        public string ModelId { get; set; }
        public string Label { get; set; }
        public double Confidence { get; set; }
        public Dictionary<string, object> Metadata { get; set; }

        public PredictionResult()
        {
            Metadata = new Dictionary<string, object>();
        }
    }
}
