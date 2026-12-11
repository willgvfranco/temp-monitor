using LibreHardwareMonitor.Hardware;
using NSubstitute;

namespace TempMonitor.Tests;

/// <summary>Builds fake LibreHardwareMonitor hardware/sensors without touching real drivers.</summary>
static class Fakes
{
    public static ISensor Sensor(string name, SensorType type, float? value)
    {
        var s = Substitute.For<ISensor>();
        s.Name.Returns(name);
        s.SensorType.Returns(type);
        s.Value.Returns(value);
        return s;
    }

    public static IHardware Hardware(HardwareType type, ISensor[] sensors, params IHardware[] sub)
    {
        var h = Substitute.For<IHardware>();
        h.HardwareType.Returns(type);
        h.Sensors.Returns(sensors);
        h.SubHardware.Returns(sub);
        return h;
    }

    public static ISensor Temp(string name, float? value) => Sensor(name, SensorType.Temperature, value);
}
