using ToroTech.Core.Domain;

namespace ToroTech.Core.Application
{
    /// <summary>
    /// Production statistics tracking contract.
    /// </summary>
    public interface IProductionStatistics
    {
        void RecordCycle(bool isPass);
        int GetCycleCount();
        int GetPassCount();
        int GetFailCount();
        double GetYield();
        void ResetCounters();
    }
}
