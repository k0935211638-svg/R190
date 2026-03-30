using System.Collections.Generic;

namespace IndustrialAutomation.Domain.ValueObjects;

public class BbuStDeclaration
{
    public Dictionary<string, BbuWorksheetData> Worksheets { get; set; } = new();
    public DateTime CreatedDate { get; set; } = DateTime.Now;
    public string Version { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
}

public class BbuWorksheetData
{
    public string Name { get; set; } = string.Empty;
    public List<BbuVariable> Variables { get; set; } = new();
    public List<BbuIoMapping> IoMappings { get; set; } = new();
    public List<BbuConnectionSetting> ConnectionSettings { get; set; } = new();
}

public class BbuVariable
{
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string InitialValue { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public bool IsInput { get; set; }
    public bool IsOutput { get; set; }
    public string Unit { get; set; } = string.Empty;
    public double? MinValue { get; set; }
    public double? MaxValue { get; set; }
}

public class BbuIoMapping
{
    public string Name { get; set; } = string.Empty;
    public string InputAddress { get; set; } = string.Empty;
    public string OutputAddress { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string DataType { get; set; } = string.Empty;
    public bool IsDigital { get; set; } = true;
    public int BitPosition { get; set; }
    public string DeviceType { get; set; } = string.Empty; // KV-8000, BBU, etc.
}

public class BbuConnectionSetting
{
    public string Name { get; set; } = string.Empty;
    public string IpAddress { get; set; } = string.Empty;
    public string Port { get; set; } = string.Empty;
    public string Protocol { get; set; } = string.Empty; // TCP, UDP, Modbus等
    public string Description { get; set; } = string.Empty;
    public int Timeout { get; set; } = 5000;
    public int RetryCount { get; set; } = 3;
    public Dictionary<string, string> ExtendedProperties { get; set; } = new();
}