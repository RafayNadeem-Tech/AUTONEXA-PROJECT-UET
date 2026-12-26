namespace AutoNexaAndroid.Services;

// BusyGuard: double-tap / re-entrancy protection for buttons and loads.
// TryEnter returns false when work is already running.
public class BusyGuard
{
    private int busy;
    public bool TryEnter() => Interlocked.Exchange(ref busy, 1) == 0;
    public void Exit() => Interlocked.Exchange(ref busy, 0);
    public bool IsBusy => busy == 1;
}
