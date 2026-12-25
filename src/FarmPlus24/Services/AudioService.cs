using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace FarmPlus24.Services;

public static class AudioService
{
    private const uint MessageBeepAsterisk = 0x00000040;
    private const uint MessageBeepExclamation = 0x00000030;
    private const uint MessageBeepHand = 0x00000010;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool MessageBeep(uint type);

    // Голос SAPI запускается в отдельном потоке, чтобы не блокировать интерфейс WPF.
    public static void PlayLoginSuccess() =>
        SpeakOrFallback("Вход выполнен", MessageBeepExclamation);

    public static void PlayRegistrationSuccess() =>
        SpeakOrFallback("Регистрация прошла успешно", MessageBeepExclamation);

    public static void PlayOrderReserved() =>
        SpeakOrFallback("Заказ зарезервирован", MessageBeepExclamation);

    public static void PlayFound() =>
        SpeakOrFallback("Препарат найден", MessageBeepAsterisk);

    public static void PlaySuccess() => PlayFallback(MessageBeepExclamation);
    public static void PlayError() => PlayFallback(MessageBeepHand);

    private static void SpeakOrFallback(string phrase, uint fallback)
    {
        _ = Task.Run(() =>
        {
            object? voice = null;
            try
            {
                Type? voiceType = Type.GetTypeFromProgID("SAPI.SpVoice");
                if (voiceType is null)
                {
                    PlayFallback(fallback);
                    return;
                }

                voice = Activator.CreateInstance(voiceType);
                if (voice is null)
                {
                    PlayFallback(fallback);
                    return;
                }

                ((dynamic)voice).Speak(phrase, 0);
            }
            catch
            {
                PlayFallback(fallback);
            }
            finally
            {
                if (voice is not null && Marshal.IsComObject(voice))
                {
                    try { Marshal.FinalReleaseComObject(voice); }
                    catch { /* звук не должен ломать основную операцию */ }
                }
            }
        });
    }

    private static void PlayFallback(uint type)
    {
        try { MessageBeep(type); }
        catch { /* звук необязателен для выполнения бизнес-операции */ }
    }
}
