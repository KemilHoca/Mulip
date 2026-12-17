using System.Runtime.Versioning;
using System.Text;
using Mulip.Application.Playback;
using Tmds.DBus.Protocol;

namespace Mulip.Platform;

/// <summary>
/// Linux masaüstünün medya kutusu ve medya tuşları (MPRIS). Şarkı yokken veya hesap kilitliyken Mulip listeden tümüyle
/// kalkar.
/// </summary>
[SupportedOSPlatform("linux")]
internal sealed class LinuxMediaControls : ISystemMediaControls, IPathMethodHandler, IDisposable
{
    public const string BusName = "org.mpris.MediaPlayer2.mulip";

    private const string RootType = "org.mpris.MediaPlayer2";
    private const string PlayerType = "org.mpris.MediaPlayer2.Player";
    private const string PropertiesType = "org.freedesktop.DBus.Properties";

    /// <summary>Masaüstü konumu kendisi ilerletir; bundan büyük sıçramalar ayrıca bildirilir.</summary>
    private static readonly TimeSpan PositionTolerance = TimeSpan.FromSeconds(2);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Lock _state = new();
    private DBusConnection? _connection;
    private MediaDisplay? _shown;
    private DateTimeOffset _shownAt;
    private int _track;
    private bool _isRegistered;

    public event EventHandler<MediaCommand>? CommandReceived;

    public event EventHandler<TimeSpan>? SeekRequested;

    public string Path => "/org/mpris/MediaPlayer2";

    public bool HandlesChildPaths => false;

    private MediaDisplay? Shown
    {
        get
        {
            lock (_state)
            {
                return _shown;
            }
        }
    }

    private TimeSpan PositionNow
    {
        get
        {
            lock (_state)
            {
                return PositionAt(DateTimeOffset.UtcNow);
            }
        }
    }

    private string TrackPath
    {
        get
        {
            lock (_state)
            {
                return $"/org/mulip/track/{_track}";
            }
        }
    }

    public void Attach(nint window)
    {
    }

    public void Show(MediaDisplay? display)
    {
        bool isChanged, hasJumped;
        lock (_state)
        {
            var (before, now) = (_shown, DateTimeOffset.UtcNow);
            var isNewSong = (before?.Title, before?.Artist, before?.ArtworkPath, before?.Duration)
                != (display?.Title, display?.Artist, display?.ArtworkPath, display?.Duration);
            isChanged = isNewSong || (before?.IsPlaying, before?.HasNext) != (display?.IsPlaying, display?.HasNext);
            hasJumped = !isNewSong && display is not null && (PositionAt(now) - display.Position).Duration() > PositionTolerance;
            (_shown, _shownAt) = (display, now);
            _track += isNewSong ? 1 : 0;
        }

        if (isChanged || hasJumped)
        {
            _ = NotifyAsync(isChanged, hasJumped);
        }
    }

    public void Dispose() => _connection?.Dispose();

    public ValueTask HandleMethodAsync(MethodContext context)
    {
        if (context.IsDBusIntrospectRequest)
        {
            context.ReplyIntrospectXml(
                [IntrospectionXml.DBusProperties, IntrospectionXml.DBusIntrospectable, Description], ReadOnlySpan<string>.Empty);
            return ValueTask.CompletedTask;
        }

        var reader = context.Request.GetBodyReader();
        switch (context.Request.InterfaceAsString, context.Request.MemberAsString)
        {
            case (PropertiesType, "Get"):
                ReplyProperty(context, reader.ReadString(), reader.ReadString());
                break;
            case (PropertiesType, "GetAll"):
                var properties = PropertiesOf(reader.ReadString());
                Reply(context, "a{sv}", (ref MessageWriter writer) => writer.WriteDictionary(properties));
                break;
            case (PlayerType, "Play"):
                Send(context, MediaCommand.Play);
                break;
            case (PlayerType, "Pause" or "Stop"):
                Send(context, MediaCommand.Pause);
                break;
            case (PlayerType, "PlayPause"):
                Send(context, Shown?.IsPlaying == true ? MediaCommand.Pause : MediaCommand.Play);
                break;
            case (PlayerType, "Next"):
                Send(context, MediaCommand.Next);
                break;
            case (PlayerType, "Previous"):
                Send(context, MediaCommand.Previous);
                break;
            case (PlayerType, "Seek"):
                Seek(PositionNow + TimeSpan.FromMicroseconds(reader.ReadInt64()));
                Reply(context);
                break;
            case (PlayerType, "SetPosition"):
                // Bu arada şarkı değiştiyse eski şarkı için gelen istek yok sayılır.
                if (reader.ReadObjectPathAsString() == TrackPath)
                {
                    Seek(TimeSpan.FromMicroseconds(reader.ReadInt64()));
                }

                Reply(context);
                break;
            case (RootType, "Raise" or "Quit"):
                // CanRaise ve CanQuit false'tur; yine de çağıran program hata almaz.
                Reply(context);
                break;
            default:
                context.ReplyUnknownMethodError();
                break;
        }

        return ValueTask.CompletedTask;
    }

    private TimeSpan PositionAt(DateTimeOffset now) => _shown is not { } shown ? TimeSpan.Zero
        : shown.IsPlaying ? shown.Position + (now - _shownAt) : shown.Position;

    private void Seek(TimeSpan position) => SeekRequested?.Invoke(this, position < TimeSpan.Zero ? TimeSpan.Zero : position);

    private void Send(MethodContext context, MediaCommand command)
    {
        CommandReceived?.Invoke(this, command);
        Reply(context);
    }

    private async Task NotifyAsync(bool isChanged, bool hasJumped)
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (Shown is null)
            {
                if (_isRegistered)
                {
                    _isRegistered = false;
                    await _connection!.ReleaseNameAsync(BusName).ConfigureAwait(false);
                }

                return;
            }

            if (!_isRegistered)
            {
                await RegisterAsync().ConfigureAwait(false);
                return;
            }

            if (isChanged)
            {
                var properties = PlayerProperties();
                _connection!.TrySendMessage(Signal(PropertiesType, "PropertiesChanged", "sa{sv}as", (ref MessageWriter writer) =>
                {
                    writer.WriteString(PlayerType);
                    writer.WriteDictionary(properties);
                    writer.WriteArray(Array.Empty<string>());
                }));
            }

            if (hasJumped)
            {
                _connection!.TrySendMessage(Signal(PlayerType, "Seeked", "x", (ref MessageWriter writer) => writer.WriteInt64(Microseconds(PositionNow))));
            }
        }
        catch (Exception exception) when (DBus.IsExpected(exception))
        {
            // Masaüstü medya kutusu olmadan da oynatıcı çalışır.
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task RegisterAsync()
    {
        if (_connection is null)
        {
            if (DBusAddress.Session is not { Length: > 0 } address)
            {
                return;
            }

            var connection = new DBusConnection(address);
            await connection.ConnectAsync().ConfigureAwait(false);
            connection.AddMethodHandler(this);
            _connection = connection;
        }

        _isRegistered = await _connection.TryRequestNameAsync(BusName, RequestNameOptions.None).ConfigureAwait(false);
    }

    private MessageBuffer Signal(string type, string member, string signature, DBus.WriteArguments write)
    {
        var writer = _connection!.GetMessageWriter();
        try
        {
            writer.WriteSignalHeader(null, Path, type, member, signature);
            write(ref writer);
            return writer.CreateMessage();
        }
        finally
        {
            writer.Dispose();
        }
    }

    private Dictionary<string, VariantValue> PlayerProperties()
    {
        var display = Shown;
        var metadata = new Dict<string, VariantValue> { { "mpris:trackid", VariantValue.ObjectPath(new ObjectPath(TrackPath)) } };
        if (display is not null)
        {
            metadata.Add("xesam:title", VariantValue.String(display.Title));
            metadata.Add("xesam:artist", VariantValue.Array((string[])[display.Artist]));
            metadata.Add("mpris:length", VariantValue.Int64(Microseconds(display.Duration)));
            if (display.ArtworkPath is { } artwork)
            {
                metadata.Add("mpris:artUrl", VariantValue.String(new Uri(artwork).AbsoluteUri));
            }
        }

        return new Dictionary<string, VariantValue>
        {
            ["PlaybackStatus"] = VariantValue.String(display is null ? "Stopped" : display.IsPlaying ? "Playing" : "Paused"),
            ["Metadata"] = metadata.AsVariantValue(),
            ["Position"] = VariantValue.Int64(Microseconds(PositionNow)),
            ["Rate"] = VariantValue.Double(1),
            ["MinimumRate"] = VariantValue.Double(1),
            ["MaximumRate"] = VariantValue.Double(1),
            ["CanGoNext"] = VariantValue.Bool(display?.HasNext == true),
            ["CanGoPrevious"] = VariantValue.Bool(display is not null),
            ["CanPlay"] = VariantValue.Bool(display is not null),
            ["CanPause"] = VariantValue.Bool(display is not null),
            ["CanSeek"] = VariantValue.Bool(display is not null),
            ["CanControl"] = VariantValue.Bool(true),
        };
    }

    private Dictionary<string, VariantValue> PropertiesOf(string type) => type switch
    {
        PlayerType => PlayerProperties(),
        RootType => new Dictionary<string, VariantValue>
        {
            ["Identity"] = VariantValue.String("Mulip"),
            ["DesktopEntry"] = VariantValue.String("mulip"),
            ["CanQuit"] = VariantValue.Bool(false),
            ["CanRaise"] = VariantValue.Bool(false),
            ["HasTrackList"] = VariantValue.Bool(false),
            ["SupportedUriSchemes"] = VariantValue.Array(Array.Empty<string>()),
            ["SupportedMimeTypes"] = VariantValue.Array(Array.Empty<string>()),
        },
        _ => [],
    };

    private void ReplyProperty(MethodContext context, string type, string name)
    {
        if (PropertiesOf(type).TryGetValue(name, out var value))
        {
            Reply(context, "v", (ref MessageWriter writer) => writer.WriteVariant(value));
        }
        else
        {
            context.ReplyError("org.freedesktop.DBus.Error.UnknownProperty", name);
        }
    }

    private static void Reply(MethodContext context, string? signature = null, DBus.WriteArguments? write = null)
    {
        if (context.NoReplyExpected)
        {
            return;
        }

        var writer = context.CreateReplyWriter(signature);
        try
        {
            write?.Invoke(ref writer);
            context.Reply(writer.CreateMessage());
        }
        finally
        {
            writer.Dispose();
        }
    }

    private static long Microseconds(TimeSpan time) => (long)time.TotalMicroseconds;

    private static ReadOnlyMemory<byte> Description { get; } = Encoding.UTF8.GetBytes("""
        <interface name="org.mpris.MediaPlayer2">
          <method name="Raise"/><method name="Quit"/>
          <property name="Identity" type="s" access="read"/><property name="DesktopEntry" type="s" access="read"/>
          <property name="CanQuit" type="b" access="read"/><property name="CanRaise" type="b" access="read"/>
          <property name="HasTrackList" type="b" access="read"/>
          <property name="SupportedUriSchemes" type="as" access="read"/><property name="SupportedMimeTypes" type="as" access="read"/>
        </interface>
        <interface name="org.mpris.MediaPlayer2.Player">
          <method name="Play"/><method name="Pause"/><method name="PlayPause"/><method name="Stop"/><method name="Next"/><method name="Previous"/>
          <method name="Seek"><arg name="Offset" type="x" direction="in"/></method>
          <method name="SetPosition"><arg name="TrackId" type="o" direction="in"/><arg name="Position" type="x" direction="in"/></method>
          <signal name="Seeked"><arg name="Position" type="x"/></signal>
          <property name="PlaybackStatus" type="s" access="read"/><property name="Metadata" type="a{sv}" access="read"/>
          <property name="Position" type="x" access="read"/><property name="Rate" type="d" access="read"/>
          <property name="MinimumRate" type="d" access="read"/><property name="MaximumRate" type="d" access="read"/>
          <property name="CanGoNext" type="b" access="read"/><property name="CanGoPrevious" type="b" access="read"/>
          <property name="CanPlay" type="b" access="read"/><property name="CanPause" type="b" access="read"/>
          <property name="CanSeek" type="b" access="read"/><property name="CanControl" type="b" access="read"/>
        </interface>

        """);
}
