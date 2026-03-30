namespace IndustrialAutomation.Domain.Entities;

public enum WorkflowActionType
{
    Move,
    Wait,
    PLCOutput,
    PLCInput,
    ArmPick,
    ArmPlace,
    ArmMove,
    RFIDRead,
    RFIDWrite,
    SensorCheck,
    IOOutput,
    IOInput,
    CustomScript
}