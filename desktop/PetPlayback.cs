namespace Kunkun.Desktop;

internal enum PetPhase
{
    Idle,
    Basketball,
    Dance,
    Entrance,
    Departure,
    Finished
}

internal readonly record struct PetFrame(PetPhase Phase, double Seconds, int DanceIndex = -1);

internal sealed class PetPlayback
{
    internal const double IdleDurationSeconds = 20;

    private readonly double _basketballDuration;
    private readonly IReadOnlyList<double> _danceDurations;
    private readonly double _entranceDuration;
    private readonly int _originalDanceIndex;
    private readonly int _clickedDanceIndex;
    private bool _nextAutomaticIsDance;
    private double _departureDuration;
    private PetPhase _phase;
    private double _phaseStartedAt = double.NaN;
    private int _danceIndex = -1;

    internal PetPlayback(double basketballDurationSeconds, IReadOnlyList<double>? danceDurations = null,
        double entranceDurationSeconds = 0, int originalDanceIndex = -1, int clickedDanceIndex = -1,
        bool? firstAutomaticIsDance = null)
    {
        _basketballDuration = basketballDurationSeconds;
        _danceDurations = danceDurations ?? Array.Empty<double>();
        _entranceDuration = entranceDurationSeconds;
        _originalDanceIndex = HasDance(originalDanceIndex) ? originalDanceIndex : -1;
        _clickedDanceIndex = HasDance(clickedDanceIndex) ? clickedDanceIndex : -1;
        _nextAutomaticIsDance = _originalDanceIndex >= 0 && (firstAutomaticIsDance ?? Random.Shared.Next(2) == 0);
        _phase = entranceDurationSeconds is > 0 and < double.PositiveInfinity ? PetPhase.Entrance : PetPhase.Idle;
    }

    internal PetFrame Tick(double now, bool allowAutomatic = true)
    {
        if (double.IsNaN(_phaseStartedAt))
            _phaseStartedAt = now;

        double elapsed = now - _phaseStartedAt;

        if (_phase == PetPhase.Idle && allowAutomatic && elapsed >= IdleDurationSeconds)
        {
            _phase = _nextAutomaticIsDance ? PetPhase.Dance : PetPhase.Basketball;
            _danceIndex = _nextAutomaticIsDance ? _originalDanceIndex : -1;
            _nextAutomaticIsDance = _originalDanceIndex >= 0 && !_nextAutomaticIsDance;
            _phaseStartedAt = now;
            return new PetFrame(_phase, 0, _danceIndex);
        }

        double duration = _phase switch
        {
            PetPhase.Entrance => _entranceDuration,
            PetPhase.Basketball => _basketballDuration,
            PetPhase.Dance => _danceDurations[_danceIndex],
            PetPhase.Departure => _departureDuration,
            _ => double.PositiveInfinity
        };
        if (elapsed >= duration)
        {
            if (_phase == PetPhase.Departure)
            {
                _phase = PetPhase.Finished;
                _phaseStartedAt = now;
                return new PetFrame(_phase, 0);
            }
            RestartIdle(now);
            return new PetFrame(PetPhase.Idle, 0);
        }

        return new PetFrame(_phase, elapsed, _danceIndex);
    }

    internal bool TryStartClickedDance(double now)
    {
        if (_phase is not (PetPhase.Idle or PetPhase.Basketball) || _clickedDanceIndex < 0)
            return false;

        _phase = PetPhase.Dance;
        _phaseStartedAt = now;
        _danceIndex = _clickedDanceIndex;
        return true;
    }

    internal bool TryStartDeparture(double now, double duration)
    {
        if (_phase is PetPhase.Departure or PetPhase.Finished || duration is not (> 0 and < double.PositiveInfinity))
            return false;

        _phase = PetPhase.Departure;
        _phaseStartedAt = now;
        _departureDuration = duration;
        _danceIndex = -1;
        return true;
    }

    internal void RestartIdle(double now)
    {
        if (_phase is PetPhase.Departure or PetPhase.Finished)
            return;

        _phase = PetPhase.Idle;
        _phaseStartedAt = now;
        _danceIndex = -1;
    }

    private bool HasDance(int index) => index >= 0 && index < _danceDurations.Count
        && _danceDurations[index] is > 0 and < double.PositiveInfinity;
}
