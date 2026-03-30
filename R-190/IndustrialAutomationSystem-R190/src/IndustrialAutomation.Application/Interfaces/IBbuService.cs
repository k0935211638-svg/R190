using System;
using System.Threading.Tasks;
using IndustrialAutomation.Domain.ValueObjects;

namespace IndustrialAutomation.Application.Interfaces;

public interface IBbuService : IDisposable
{
    Task<ActionResult<BbuStDeclaration>> LoadBbuDeclarationAsync(string filePath);
    Task<ActionResult> ConnectToBbuAsync(BbuConnectionSetting connectionSettings);
    Task<ActionResult> DisconnectFromBbuAsync();
    Task<ActionResult> WriteBbuOutputAsync(string address, object value);
    Task<ActionResult<object>> ReadBbuInputAsync(string address);
    Task<ActionResult> SynchronizeIoMappingsAsync(BbuWorksheetData worksheetData);
    bool IsConnected { get; }
}