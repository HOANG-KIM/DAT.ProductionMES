using System.IO.Ports;
using System.Text;
using ProductionMES.Tester.Simulator;

// Công cụ giả lập máy thông điện ESP32 (US-14 / spec-app 12.2) để phát triển/kiểm thử Station.Wpf khi chưa có máy thật.
//
// Cách dùng với cặp cổng COM ảo (com0com, vd COM5 <-> COM6):
//   - Station.Wpf/appsettings.json: "Tester": { "PortName": "COM5", ... }
//   - Chạy công cụ này với cổng còn lại:  dotnet run --project tools/ProductionMES.Tester.Simulator -- COM6
// Phím điều khiển (giả lập thao tác tại máy):
//   i  đặt dây lên jig (bắt đầu thông điện)      p  kết quả PASS (OK)       f  kết quả FAIL (NG)
//   r  rút dây khỏi jig                           m  bật/tắt trả PONG (giả lập máy treo)
//   b  reset máy (EN): BOOT mới, SEQ về 0         g  bật/tắt "chưa có mẫu" (GM=0000)
//   l  Learn + Lưu mẫu mới (gửi #GOLDEN)         o  bật/tắt chế độ firmware CŨ (không NETS/GOLDEN)
//   n  bật/tắt NGLOCK (firmware khóa máy khi NG, US-37; mặc định TẮT = firmware cũ) — kèm reset máy để gửi #HELLO mới
//   s  in trạng thái                              q  thoát
// Tuỳ chọn --ng-lock: bật NGLOCK ngay từ đầu. NG khóa máy (PONG ST=WAIT_NG) tới khi App gửi SAVED/DISCARD; rút dây không VOID.
// Tuỳ chọn --profile <file.json>: nạp mẫu dây (số pin, GM, mẫu chuẩn, ca lỗi) thay cho mẫu 16P mặc định, vd
//   dotnet run --project tools/ProductionMES.Tester.Simulator -- COM6 --profile tools/ProductionMES.Tester.Simulator/profiles/harness-64p.json
// Khi có profile: phím f = lần lượt từng ca lỗi trong profile, phím 1..9 = chọn đúng ca lỗi đó, k = in danh sách ca lỗi,
// l = Learn + Lưu mẫu "learn" của profile.
HarnessProfile? profile = null;
var positional = new List<string>();
var ngLock = false;
for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--ng-lock")
    {
        ngLock = true;
    }
    else if (args[i] == "--profile" && i + 1 < args.Length)
    {
        try
        {
            profile = HarnessProfile.Load(args[++i]);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Không đọc được profile: {ex.Message}");
            return 3;
        }
    }
    else
    {
        positional.Add(args[i]);
    }
}

if (positional.Count < 1)
{
    Console.WriteLine("Cách dùng: ProductionMES.Tester.Simulator <COMx> [baud=115200] [--profile <file.json>] [--ng-lock]");
    return 1;
}

var portName = positional[0];
var baud = positional.Count > 1 && int.TryParse(positional[1], out var b) ? b : 115200;

using var port = new SerialPort(portName, baud, Parity.None, 8, StopBits.One)
{
    Handshake = Handshake.None,
    DtrEnable = false,
    RtsEnable = false,
    ReadTimeout = 200,
    WriteTimeout = 1000,
};

try
{
    port.Open();
}
catch (Exception ex)
{
    Console.WriteLine($"Không mở được {portName}: {ex.Message}");
    return 2;
}

var writeLock = new object();
var machine = new MachineSimulator { NgLock = ngLock };
var defaultGm = "3A7F";
var nextFault = 0;
if (profile is not null)
{
    machine.FirmwareVersion = profile.FirmwareVersion;
    machine.Pins = profile.Pins;
    machine.GoldenCrc = profile.GoldenGm;
    machine.GoldenNets = profile.GoldenNets;
    defaultGm = profile.GoldenGm;
    Console.WriteLine($"Profile: {profile.Name} — {profile.Pins}P, GM={profile.GoldenGm}, {profile.Faults.Count} ca lỗi (phím k để xem).");
}

void FailWith(HarnessProfile.FaultCase fault)
{
    machine.FinishTest(pass: false, fault.Nets);
    Console.WriteLine($"[FAIL {fault.Id}] {fault.Description} — App phải báo: {fault.ExpectedDefect}");
}
machine.Send += line =>
{
    lock (writeLock)
    {
        try
        {
            var bytes = Encoding.ASCII.GetBytes(line + "\n");
            port.Write(bytes, 0, bytes.Length);
            Console.WriteLine($"  máy -> App: {line}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"  (ghi lỗi: {ex.Message})");
        }
    }
};

using var cts = new CancellationTokenSource();

var reader = new Thread(() =>
{
    var buffer = new byte[256];
    var line = new StringBuilder();
    while (!cts.IsCancellationRequested)
    {
        int read;
        try
        {
            read = port.Read(buffer, 0, buffer.Length);
        }
        catch (TimeoutException)
        {
            continue;
        }
        catch
        {
            return;
        }

        for (var i = 0; i < read; i++)
        {
            if (buffer[i] == (byte)'\n')
            {
                var text = line.ToString().TrimEnd('\r');
                line.Clear();
                if (!text.StartsWith("#PING", StringComparison.Ordinal))
                {
                    Console.WriteLine($"  App -> máy: {text}");
                }

                machine.HandleLine(text);
            }
            else
            {
                line.Append((char)buffer[i]);
            }
        }
    }
})
{
    IsBackground = true,
};
reader.Start();

var ticker = new Thread(() =>
{
    while (!cts.IsCancellationRequested)
    {
        machine.Tick();
        Thread.Sleep(100);
    }
})
{
    IsBackground = true,
};
ticker.Start();

Console.WriteLine($"Giả lập máy thông điện trên {portName} @ {baud}. BOOT={machine.BootId}. Phím: i p f r m b g l o n s q (NGLOCK={(machine.NgLock ? "BẬT" : "tắt")}){(profile is null ? string.Empty : " | 1..9 k")}");
machine.Boot(machine.BootId);

while (true)
{
    var key = Console.ReadKey(true).KeyChar;
    switch (char.ToLowerInvariant(key))
    {
        case 'i':
            machine.InsertWire();
            Console.WriteLine("[đặt dây] -> TESTING");
            break;
        case 'p':
            machine.FinishTest(pass: true);
            Console.WriteLine($"[PASS] state={machine.StateName} (App kết nối: {machine.IsAppConnected})");
            break;
        case 'f' when profile is { Faults.Count: > 0 }:
            FailWith(profile.Faults[nextFault]);
            nextFault = (nextFault + 1) % profile.Faults.Count;
            break;
        case >= '1' and <= '9' when profile is not null && key - '1' < profile.Faults.Count:
            FailWith(profile.Faults[key - '1']);
            break;
        case 'k' when profile is not null:
            for (var i = 0; i < profile.Faults.Count; i++)
            {
                Console.WriteLine($"  {i + 1}. [{profile.Faults[i].Id}] {profile.Faults[i].Description} -> {profile.Faults[i].ExpectedDefect}");
            }

            break;
        case 'f':
            machine.FinishTest(pass: false);
            Console.WriteLine(machine.SupportsNets ? "[FAIL] -> WAIT_REMOVE (gửi RESULT R=NG kèm NETS)" : "[FAIL] -> WAIT_REMOVE (firmware cũ: không gửi gì)");
            break;
        case 'r':
            machine.RemoveWire();
            Console.WriteLine("[rút dây] -> IDLE");
            break;
        case 'm':
            machine.RespondToPing = !machine.RespondToPing;
            Console.WriteLine($"[trả PONG] = {machine.RespondToPing}");
            break;
        case 'b':
            machine.Boot();
            Console.WriteLine($"[reset máy] BOOT={machine.BootId}");
            break;
        case 'g':
            machine.GoldenCrc = machine.GoldenCrc == "0000" ? defaultGm : "0000";
            Console.WriteLine($"[GM] = {machine.GoldenCrc}");
            break;
        case 'l' when profile?.Learn is not null:
            machine.LearnAndSave(profile.Learn.Gm, profile.Learn.Nets);
            defaultGm = profile.Learn.Gm;
            Console.WriteLine($"[Learn + Lưu] GM={profile.Learn.Gm}, mẫu mới {profile.Learn.Nets}");
            break;
        case 'l':
            machine.LearnAndSave("91C2", "1-2;3-4;5-6;7-8;9-10");
            Console.WriteLine("[Learn + Lưu] GM=91C2, mẫu mới 1-2;3-4;5-6;7-8;9-10");
            break;
        case 'o':
            machine.SupportsNets = !machine.SupportsNets;
            Console.WriteLine($"[firmware v2 (NETS/GOLDEN)] = {machine.SupportsNets}");
            break;
        case 'n':
            machine.NgLock = !machine.NgLock;
            machine.Boot();
            Console.WriteLine($"[NGLOCK] = {machine.NgLock} (đã reset máy: BOOT={machine.BootId})");
            break;
        case 's':
            Console.WriteLine($"state={machine.StateName} seq={machine.PendingSeq} boot={machine.BootId} appKetNoi={machine.IsAppConnected}");
            break;
        case 'q':
            cts.Cancel();
            return 0;
    }
}
