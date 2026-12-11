using LibreHardwareMonitor.Hardware;
using NSubstitute;
using static TempMonitor.Tests.Fakes;

namespace TempMonitor.Tests;

public class SensorPickerTests
{
    static IComputer Computer(params IHardware[] hardware)
    {
        var c = Substitute.For<IComputer>();
        c.Hardware.Returns(hardware);
        return c;
    }

    static double? Read(IComputer c, int metric) => MainForm.CreateMetrics()[metric].Find(c)?.Value;

    const int CpuTemp = 0, CpuHottestCore = 1, CpuLoad = 2, CpuPower = 3, GpuTemp = 4, GpuHotSpot = 5, GpuLoad = 6, GpuPower = 7;

    [Fact]
    public void Intel_cpu_uses_package_and_core_max()
    {
        var cpu = Hardware(HardwareType.Cpu, [
            Temp("Core #1", 60), Temp("Core Max", 75), Temp("CPU Package", 70), Temp("Core Average", 65),
            Sensor("CPU Total", SensorType.Load, 33), Sensor("CPU Package", SensorType.Power, 28),
        ]);
        var c = Computer(cpu);

        Assert.Equal(70, Read(c, CpuTemp));
        Assert.Equal(75, Read(c, CpuHottestCore));
        Assert.Equal(33, Read(c, CpuLoad));
        Assert.Equal(28, Read(c, CpuPower));
    }

    [Fact]
    public void Amd_ryzen_uses_tctl_tdie_and_package_power()
    {
        var cpu = Hardware(HardwareType.Cpu, [
            Temp("Core (Tctl/Tdie)", 68), Temp("CCD1 (Tdie)", 66),
            Sensor("Package", SensorType.Power, 42),
        ]);
        var c = Computer(cpu);

        Assert.Equal(68, Read(c, CpuTemp));
        Assert.Equal(68, Read(c, CpuHottestCore));
        Assert.Equal(42, Read(c, CpuPower));
    }

    [Fact]
    public void Name_order_wins_over_sensor_order()
    {
        // "CPU Package" is listed before "Core Max" in the metric, so it wins even if Core Max comes first.
        var c = Computer(Hardware(HardwareType.Cpu, [Temp("Core Max", 90), Temp("CPU Package", 70)]));
        Assert.Equal(70, Read(c, CpuTemp));
    }

    [Fact]
    public void Unknown_names_fall_back_to_hottest_sensor()
    {
        var c = Computer(Hardware(HardwareType.Cpu, [Temp("Mystery A", 55), Temp("Mystery B", 81), Temp("Mystery C", 60)]));
        Assert.Equal(81, Read(c, CpuTemp));
    }

    [Fact]
    public void No_fallback_returns_null_when_name_missing()
    {
        var c = Computer(Hardware(HardwareType.GpuNvidia, [Temp("GPU Core", 60), Temp("GPU Memory", 90)]));
        Assert.Null(Read(c, GpuHotSpot));
        Assert.Equal(60, Read(c, GpuTemp));
    }

    [Fact]
    public void Fallback_ignores_sensors_of_other_types()
    {
        var hw = Hardware(HardwareType.Cpu, [Temp("Mystery", 50), Sensor("Mystery load", SensorType.Load, 99)]);
        var hit = SensorPicker.Pick([hw], SensorPicker.Cpu, SensorType.Temperature, true, "Nope");
        Assert.Equal(50, hit?.Value);
    }

    [Fact]
    public void Zero_power_is_treated_as_missing()
    {
        var c = Computer(Hardware(HardwareType.Cpu, [Sensor("CPU Package", SensorType.Power, 0), Sensor("Package", SensorType.Power, 0)]));
        Assert.Null(Read(c, CpuPower));
    }

    [Fact]
    public void Zero_power_falls_through_to_next_name()
    {
        var c = Computer(Hardware(HardwareType.Cpu, [Sensor("CPU Package", SensorType.Power, 0), Sensor("Package", SensorType.Power, 15)]));
        Assert.Equal(15, Read(c, CpuPower));
    }

    [Fact]
    public void Zero_is_valid_for_non_power_sensors()
    {
        var c = Computer(Hardware(HardwareType.Cpu, [Sensor("CPU Total", SensorType.Load, 0)]));
        Assert.Equal(0, Read(c, CpuLoad));
    }

    [Fact]
    public void Distance_to_tjmax_is_never_picked()
    {
        // Distance to TjMax is a margin (high = cool); it must not win the "hottest" fallback.
        var c = Computer(Hardware(HardwareType.Cpu, [Temp("CPU Core #1 Distance to TjMax", 95), Temp("Core #1", 48)]));
        Assert.Equal(48, Read(c, CpuTemp));
    }

    [Fact]
    public void Sensors_without_value_are_ignored()
    {
        var c = Computer(Hardware(HardwareType.Cpu, [Temp("CPU Package", null), Temp("Core Max", 77)]));
        Assert.Equal(77, Read(c, CpuTemp));
    }

    [Fact]
    public void Sub_hardware_sensors_are_searched()
    {
        var sub = Hardware(HardwareType.Cpu, [Temp("CPU Package", 64)]);
        var c = Computer(Hardware(HardwareType.Cpu, [], sub));
        Assert.Equal(64, Read(c, CpuTemp));
    }

    [Fact]
    public void Dedicated_gpu_wins_over_integrated()
    {
        var intel = Hardware(HardwareType.GpuIntel, [Temp("GPU Core", 50), Sensor("D3D 3D", SensorType.Load, 10)]);
        var nvidia = Hardware(HardwareType.GpuNvidia, [Temp("GPU Core", 72), Sensor("GPU Core", SensorType.Load, 85)]);
        var c = Computer(intel, nvidia);

        Assert.Equal(72, Read(c, GpuTemp));
        Assert.Equal(85, Read(c, GpuLoad));
    }

    [Fact]
    public void Amd_gpu_wins_over_intel_integrated()
    {
        var c = Computer(
            Hardware(HardwareType.GpuIntel, [Temp("GPU Core", 50)]),
            Hardware(HardwareType.GpuAmd, [Temp("GPU Core", 66)]));
        Assert.Equal(66, Read(c, GpuTemp));
    }

    [Fact]
    public void Integrated_gpu_used_when_alone()
    {
        var c = Computer(Hardware(HardwareType.GpuIntel, [Temp("GPU Core", 50), Sensor("D3D 3D", SensorType.Load, 12)]));
        Assert.Equal(50, Read(c, GpuTemp));
        Assert.Equal(12, Read(c, GpuLoad));
    }

    [Fact]
    public void Falls_to_next_gpu_type_when_dedicated_has_no_match()
    {
        // NVIDIA present but without a power sensor: the GPU power metric (no fallback) tries AMD, then Intel.
        var c = Computer(
            Hardware(HardwareType.GpuNvidia, [Temp("GPU Core", 70)]),
            Hardware(HardwareType.GpuIntel, [Sensor("GPU Power", SensorType.Power, 9)]));
        Assert.Equal(9, Read(c, GpuPower));
    }

    [Fact]
    public void Cpu_metrics_do_not_read_gpu_sensors()
    {
        var c = Computer(Hardware(HardwareType.GpuNvidia, [Temp("GPU Core", 70)]));
        Assert.Null(Read(c, CpuTemp));
    }

    [Fact]
    public void Empty_computer_returns_null_for_every_metric()
    {
        var c = Computer();
        for (int i = 0; i < MainForm.CreateMetrics().Count; i++)
            Assert.Null(Read(c, i));
    }

    [Fact]
    public void Metrics_keep_tray_indexes_and_thresholds()
    {
        var m = MainForm.CreateMetrics();
        Assert.Equal(8, m.Count);
        Assert.StartsWith("CPU temperatura", m[0].Label);
        Assert.Equal("GPU temperatura", m[4].Label);
        Assert.All(m, x => Assert.True(x.Warn < x.Hot, $"{x.Label}: warn must be below hot"));
    }
}
