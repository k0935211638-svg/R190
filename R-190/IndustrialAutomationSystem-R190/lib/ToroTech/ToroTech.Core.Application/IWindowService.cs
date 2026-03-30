using System.Threading.Tasks;

namespace ToroTech.Core.Application
{
    /// <summary>
    /// Dialog/window service contract for UI interactions.
    /// </summary>
    public interface IWindowService
    {
        Task ShowMessageAsync(string title, string message);
        Task<bool> ShowConfirmAsync(string title, string message);
        Task<string> ShowInputAsync(string title, string prompt, string defaultValue = null);
    }
}
