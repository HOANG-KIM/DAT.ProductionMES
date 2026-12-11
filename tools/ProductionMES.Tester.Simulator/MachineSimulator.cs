namespace ProductionMES.Tester.Simulator;

/// <summary>
/// Giả lập firmware máy thông điện ESP32 theo `Documents/spec-firmware-app-link.md` mục 4-5 (chỉ phần giao thức serial,
/// không mô phỏng quét pin). Logic thuần (không IO) để dùng cả cho công cụ console (<c>Program</c>, nối cổng COM ảo
/// com0com) lẫn test tích hợp của <c>Station.Tester.Tests</c>.
/// </summary>
/// <remarks>
/// Bảng xử lý <c>#BIND</c> (mục 5.3, theo đúng thứ tự): (1) đang Live scan -> TESTING; (2) kBindWait nhưng SEQ khác ->
/// BAD_SEQ; (3) kWaitSaved -> BUSY; (4) lastFail -> NG; (5) còn lại -> NO_PENDING. Mất link quá 5 giây khi đang khóa ->
/// hủy tại chỗ (không gửi được VOID).
/// US-37: bật <see cref="NgLock"/> thì NG khóa máy (<c>WAIT_NG</c>) tới khi App gửi <c>SAVED</c>/<c>DISCARD</c> — theo
/// <c>Documents/YC-firmware-khoa-may-khi-NG.md</c>: rút dây KHÔNG VOID, cắm sợi khác KHÔNG đo, <c>BIND</c> -> <c>BIND_FAIL,REASON=NG</c>,
/// <c>RESULT?</c> gửi lại đúng dòng NG, mất link tự mở khóa.
/// </remarks>
public sealed class MachineSimulator
{
    /// <summary>Quá thời gian này không có PING thì coi là mất link (D3).</summary>
    public const int LinkTimeoutMs = 5000;

    private enum St
    {
        Idle,
        Testing,
        WaitBind,
        WaitSaved,
        WaitRemove,

        /// <summary>US-37 (NGLOCK): khóa sau NG, chờ App gửi SAVED/DISCARD.</summary>
        WaitNgAck,
    }

    private readonly Func<long> _nowMs;
    private readonly object _lock = new();
    private St _st = St.Idle;
    private int _seq;
    private int _pendingSeq;
    private bool _lastFail;
    private bool _wirePresent;
    private long _lastPingMs = long.MinValue / 2;
    private string _lastResultLine = string.Empty;
    private int _bootCounter;

    public MachineSimulator(Func<long>? nowMs = null, string? bootId = null)
    {
        _nowMs = nowMs ?? (() => Environment.TickCount64);
        BootId = bootId ?? NextBootId();
    }

    /// <summary>Máy "gửi" 1 dòng cho App (không gồm '\n'). Được gọi trong lock — người nhận chỉ nên xếp hàng.</summary>
    public event Action<string>? Send;

    public string FirmwareVersion { get; set; } = "1.0.0";

    public int Pins { get; set; } = 16;

    /// <summary>GM — "0000" = chưa có mẫu.</summary>
    public string GoldenCrc { get; set; } = "3A7F";

    /// <summary>US-34: mẫu chuẩn trên máy (<c>NETS</c> dạng chuẩn hóa) — dùng cho <c>#GOLDEN</c> và làm kết quả đo mặc định khi PASS.</summary>
    public string GoldenNets { get; set; } = "1-2;3-4;5-6;7-8";

    /// <summary>
    /// US-34: true = firmware v2 (gửi NETS trong RESULT, gửi RESULT cho cả NG, trả <c>#GOLDEN?</c>); false = firmware cũ (không NETS,
    /// NG không gửi gì, <c>#GOLDEN?</c> trả <c>ERR,BAD_CMD</c>) — để kiểm thử tương thích ngược (AC7).
    /// </summary>
    public bool SupportsNets { get; set; } = true;

    /// <summary>
    /// US-37: true = firmware khóa máy khi NG (<c>#HELLO ...,NGLOCK=1</c>, <c>ST=WAIT_NG</c>); mặc định false mô phỏng firmware cũ (NG không khóa) để
    /// kiểm thử tương thích ngược (AC1). Chỉ có nghĩa khi <see cref="SupportsNets"/> = true. Đổi giá trị xong nên gọi <see cref="Boot"/> (firmware nạp lại).
    /// </summary>
    public bool NgLock { get; set; }

    public string BootId { get; private set; }

    /// <summary>false = máy vẫn nhận lệnh nhưng không trả PONG (giả lập treo).</summary>
    public bool RespondToPing { get; set; } = true;

    /// <summary>Trạng thái hiện tại theo tên <c>ST</c> của PONG.</summary>
    public string StateName
    {
        get
        {
            lock (_lock)
            {
                return StateText();
            }
        }
    }

    public int PendingSeq
    {
        get
        {
            lock (_lock)
            {
                return PongSeq();
            }
        }
    }

    public bool IsAppConnected
    {
        get
        {
            lock (_lock)
            {
                return AppConnected();
            }
        }
    }

    /// <summary>Máy vừa bật nguồn / reset (nút EN): SEQ về 0, BOOT mới, gửi <c>#HELLO</c>.</summary>
    public void Boot(string? newBootId = null)
    {
        lock (_lock)
        {
            BootId = newBootId ?? NextBootId();
            _st = St.Idle;
            _seq = 0;
            _pendingSeq = 0;
            _lastFail = false;
            _wirePresent = false;
            _lastPingMs = long.MinValue / 2;
            EmitHello();
        }
    }

    /// <summary>Đặt dây lên jig -> bắt đầu thông điện (Idle -> Testing).</summary>
    public void InsertWire()
    {
        lock (_lock)
        {
            _wirePresent = true; // WaitNgAck: cắm sợi khác vào — máy KHÔNG đo (US-37), chỉ biết có dây để chọn WaitRemove/Idle khi mở khóa.
            if (_st == St.Idle)
            {
                _st = St.Testing;
                _lastFail = false;
            }
        }
    }

    /// <summary>Kết thúc thông điện (Testing -> kết quả). OK + có App: khóa chờ quét QR + gửi RESULT; NG: không gửi gì, không khóa.</summary>
    /// <param name="pass">PASS (OK) hay FAIL (NG).</param>
    /// <param name="measuredNets">
    /// US-34: <c>NETS</c> đo được gửi kèm (dạng chuẩn hóa, spec 4.5). null = PASS đo ra đúng mẫu; FAIL mặc định đo ra mẫu thiếu net
    /// cuối (dây hở). Firmware cũ (<see cref="SupportsNets"/> = false) bỏ qua tham số này.
    /// </param>
    public void FinishTest(bool pass, string? measuredNets = null)
    {
        lock (_lock)
        {
            if (_st != St.Testing)
            {
                return;
            }

            var nets = measuredNets ?? (pass ? GoldenNets : DefaultFailNets());
            if (pass)
            {
                if (AppConnected())
                {
                    _seq++;
                    _pendingSeq = _seq;
                    _st = St.WaitBind;
                    _lastResultLine = ResultLine(_seq, "OK", nets);
                    Emit(_lastResultLine);
                }
                else
                {
                    _st = St.WaitRemove;
                }
            }
            else
            {
                _lastFail = true;
                if (SupportsNets && NgLock && AppConnected())
                {
                    // US-37: NG KHÓA máy — SEQ tăng, PONG ST=WAIT_NG,SEQ=n, tới khi App gửi SAVED/DISCARD (hoặc mất link).
                    _seq++;
                    _pendingSeq = _seq;
                    _st = St.WaitNgAck;
                    _lastResultLine = ResultLine(_seq, "NG", nets);
                    Emit(_lastResultLine);
                    return;
                }

                _st = St.WaitRemove;
                if (SupportsNets && AppConnected())
                {
                    // US-34 (D5 mới): NG cũng gửi RESULT, SEQ tăng, KHÔNG khóa, PONG vẫn SEQ=0, RESULT? không gửi lại dòng NG.
                    _seq++;
                    Emit(ResultLine(_seq, "NG", nets));
                }
            }
        }
    }

    /// <summary>
    /// US-34: Learn + Lưu mẫu mới trên máy — đổi mẫu chuẩn (GM mới) rồi, nếu App đang kết nối và là firmware v2, tự gửi <c>#GOLDEN</c> (D10).
    /// </summary>
    public void LearnAndSave(string newGoldenCrc, string newGoldenNets)
    {
        lock (_lock)
        {
            GoldenCrc = newGoldenCrc;
            GoldenNets = newGoldenNets;
            if (SupportsNets && AppConnected())
            {
                EmitGolden();
            }
        }
    }

    private string ResultLine(int seq, string r, string nets)
        => SupportsNets ? $"#RESULT,SEQ={seq},R={r},GM={GoldenCrc},NETS={nets}" : $"#RESULT,SEQ={seq},R={r},GM={GoldenCrc}";

    // Mẫu thiếu net cuối (dây hở) — đủ để App tính ra "HỞ: ..." trong demo bằng phím 'f'.
    private string DefaultFailNets()
    {
        var parts = GoldenNets.Split(';', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length <= 1 ? string.Empty : string.Join(';', parts.Take(parts.Length - 1));
    }

    private void EmitGolden() => Emit($"#GOLDEN,GM={GoldenCrc},PINS={Pins},NETS={(GoldenCrc == "0000" ? string.Empty : GoldenNets)}");

    /// <summary>Rút dây ra khỏi jig. Đang khóa (WaitBind/WaitSaved) -> gửi <c>#VOID,REASON=REMOVED</c>.</summary>
    public void RemoveWire()
    {
        lock (_lock)
        {
            _wirePresent = false;
            if (_st == St.WaitNgAck)
            {
                // US-37: rút dây KHÔNG VOID, VẪN KHÓA — chỉ App mới mở khóa được.
                return;
            }

            if (_st is St.WaitBind or St.WaitSaved)
            {
                Emit($"#VOID,SEQ={_pendingSeq},REASON=REMOVED");
            }

            _st = St.Idle;
            _pendingSeq = 0;
            _lastFail = false;
        }
    }

    /// <summary>Gọi định kỳ: phát hiện mất link khi đang khóa -> hủy tại chỗ.</summary>
    public void Tick()
    {
        lock (_lock)
        {
            if (_st is St.WaitBind or St.WaitSaved && !AppConnected())
            {
                _st = St.WaitRemove;
                _pendingSeq = 0;
            }
            else if (_st == St.WaitNgAck && !AppConnected())
            {
                // US-37: mất link -> tự hết khóa (không để kẹt khi App tắt); còn dây -> WaitRemove, không còn -> Idle.
                _pendingSeq = 0;
                _st = _wirePresent ? St.WaitRemove : St.Idle;
            }
        }
    }

    /// <summary>Xử lý 1 dòng nhận từ App.</summary>
    public void HandleLine(string line)
    {
        line = line.TrimEnd('\r', '\n');
        if (line.Length == 0 || line[0] != '#')
        {
            return;
        }

        var tokens = line[1..].Split(',');
        var command = tokens[0];
        var seq = 0;
        foreach (var token in tokens.Skip(1))
        {
            var eq = token.IndexOf('=');
            if (eq > 0 && token[..eq] == "SEQ")
            {
                int.TryParse(token[(eq + 1)..], out seq);
            }
        }

        lock (_lock)
        {
            switch (command)
            {
                case "PING":
                    OnPing();
                    break;
                case "BIND":
                    OnBind(seq);
                    break;
                case "SAVED":
                    OnSaved(seq);
                    break;
                case "DISCARD":
                    OnDiscard(seq);
                    break;
                case "RESULT?":
                    if (_st is St.WaitBind or St.WaitSaved or St.WaitNgAck)
                    {
                        Emit(_lastResultLine);
                    }
                    else
                    {
                        Emit("#ERR,CODE=NO_PENDING");
                    }

                    break;
                case "HELLO?":
                    EmitHello();
                    break;
                case "GOLDEN?":
                    // US-34: mọi trạng thái đều trả mẫu hiện có trên máy (dù GM App gửi khác); firmware cũ không biết lệnh này.
                    if (SupportsNets)
                    {
                        EmitGolden();
                    }
                    else
                    {
                        Emit("#ERR,CODE=BAD_CMD");
                    }

                    break;
                default:
                    Emit("#ERR,CODE=BAD_CMD");
                    break;
            }
        }
    }

    private void OnPing()
    {
        var wasUp = AppConnected();
        _lastPingMs = _nowMs();
        if (!wasUp)
        {
            // Link chuyển từ mất -> có: gửi HELLO (mục 4.3).
            EmitHello();
        }

        if (RespondToPing)
        {
            Emit($"#PONG,ST={StateText()},SEQ={PongSeq()}");
        }
    }

    private void OnBind(int seq)
    {
        if (_st == St.WaitBind && seq == _pendingSeq)
        {
            _st = St.WaitSaved;
            Emit($"#BIND_OK,SEQ={seq}");
            return;
        }

        if (_st == St.WaitNgAck)
        {
            Emit($"#BIND_FAIL,SEQ={seq},REASON=NG");
        }
        else if (_st == St.Testing)
        {
            Emit($"#BIND_FAIL,SEQ={seq},REASON=TESTING");
        }
        else if (_st == St.WaitBind)
        {
            Emit($"#BIND_FAIL,SEQ={seq},REASON=BAD_SEQ");
        }
        else if (_st == St.WaitSaved)
        {
            Emit($"#BIND_FAIL,SEQ={seq},REASON=BUSY");
        }
        else if (_lastFail)
        {
            Emit($"#BIND_FAIL,SEQ={seq},REASON=NG");
        }
        else
        {
            Emit($"#BIND_FAIL,SEQ={seq},REASON=NO_PENDING");
        }
    }

    private void OnSaved(int seq)
    {
        if (_st == St.WaitNgAck && seq == _pendingSeq)
        {
            Emit($"#UNLOCKED,SEQ={seq}");
            UnlockNg();
            return;
        }

        if (_st == St.WaitSaved && seq == _pendingSeq)
        {
            Emit($"#UNLOCKED,SEQ={seq}");
            _st = St.WaitRemove;
            _pendingSeq = 0;
            return;
        }

        Emit(_st is St.WaitBind or St.WaitSaved or St.WaitNgAck ? "#ERR,CODE=BAD_SEQ" : "#ERR,CODE=NO_PENDING");
    }

    private void OnDiscard(int seq)
    {
        if (_st == St.WaitNgAck && seq == _pendingSeq)
        {
            Emit($"#VOID,SEQ={seq},REASON=DISCARD");
            UnlockNg();
            return;
        }

        if (_st is St.WaitBind or St.WaitSaved && seq == _pendingSeq)
        {
            Emit($"#VOID,SEQ={seq},REASON=DISCARD");
            _st = St.WaitRemove;
            _pendingSeq = 0;
            return;
        }

        Emit(_st is St.WaitBind or St.WaitSaved or St.WaitNgAck ? "#ERR,CODE=BAD_SEQ" : "#ERR,CODE=NO_PENDING");
    }

    /// <summary>Hết khóa NG: còn dây trên jig -> WaitRemove, không còn -> Idle (chờ cắm).</summary>
    private void UnlockNg()
    {
        _pendingSeq = 0;
        _st = _wirePresent ? St.WaitRemove : St.Idle;
    }

    private bool AppConnected() => _nowMs() - _lastPingMs < LinkTimeoutMs;

    private int PongSeq() => _st is St.WaitBind or St.WaitSaved or St.WaitNgAck ? _pendingSeq : 0;

    private string StateText()
    {
        if (GoldenCrc == "0000" && _st == St.Idle)
        {
            return "NO_SAMPLE";
        }

        return _st switch
        {
            St.Idle => "IDLE",
            St.Testing => "TESTING",
            St.WaitBind => "WAIT_BIND",
            St.WaitSaved => "BINDING",
            St.WaitRemove => "WAIT_REMOVE",
            St.WaitNgAck => "WAIT_NG",
            _ => "IDLE",
        };
    }

    private void EmitHello()
        => Emit($"#HELLO,FW={FirmwareVersion},PINS={Pins},GM={GoldenCrc},BOOT={BootId}{(SupportsNets && NgLock ? ",NGLOCK=1" : string.Empty)}");

    private void Emit(string line) => Send?.Invoke(line);

    private string NextBootId()
    {
        _bootCounter++;
        return (0x8F21C04Du + (uint)_bootCounter * 0x01010101u).ToString("X8");
    }
}
