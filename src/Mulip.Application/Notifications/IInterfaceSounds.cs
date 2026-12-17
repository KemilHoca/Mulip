namespace Mulip.Application.Notifications;

/// <summary>Bildirimlerin kısa sesleri. Müzikten ayrı bir çıkış kullanır; müziği kesmez ve kısmaz.</summary>
public interface IInterfaceSounds
{
    /// <summary>Hemen döner; ses aygıtı yoksa sessizce vazgeçer.</summary>
    /// <param name="volume">0–100.</param>
    void Play(NoticeLevel level, int volume);
}
