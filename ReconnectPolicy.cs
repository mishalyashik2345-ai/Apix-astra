namespace Apix.Core;

public enum ReconnectAction { None, Wait, Start, GiveUp }

// Pure decision: never sends input, never reads credentials. The caller still has
// to verify focus, window, training and the emergency hotkey before acting.
public sealed record ReconnectState(
    bool Armed,bool Enabled,bool LoginBusy,bool InstallInProgress,bool StartInProgress,
    bool HotkeyRegistered,bool HasProfile,bool HasLoginTraining,bool HasRealmTraining,
    bool SelectLastCharacter,bool HasCharacterTraining,bool WindowValid,
    long NowMs,long? LastSignalMs,long? LastAttemptMs,int Attempts,
    int GraceMs,int CooldownMs,int MaxAttempts);

public static class ReconnectPolicy
{
    public static ReconnectAction Decide(ReconnectState s)
    {
        if(!s.Armed || !s.Enabled || s.LoginBusy || s.InstallInProgress || s.StartInProgress ||
           !s.HotkeyRegistered || !s.HasProfile || !s.HasLoginTraining || !s.HasRealmTraining ||
           (s.SelectLastCharacter && !s.HasCharacterTraining) || !s.WindowValid) return ReconnectAction.None;
        if(s.GraceMs<0 || s.CooldownMs<0 || s.MaxAttempts<1 || s.Attempts>=s.MaxAttempts) return ReconnectAction.GiveUp;
        if(s.LastSignalMs is not long signal) return ReconnectAction.Wait;
        if(s.NowMs-signal<s.GraceMs) return ReconnectAction.Wait;
        if(s.LastAttemptMs is long attempt && s.NowMs-attempt<s.CooldownMs) return ReconnectAction.Wait;
        return ReconnectAction.Start;
    }
}
