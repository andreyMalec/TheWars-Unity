using System;

public sealed class TickManager
{
    // Сколько тиков максимум догоняем за один вызов: если симуляция не успевает,
    // игра замедляется, а не уходит в "спираль смерти" (каждый кадр всё больше тиков)
    public const int MaxTicksPerAdvance = 4;

    private readonly float _tickDeltaTime;
    private float _accumulator;

    public TickManager(int tickRate)
    {
        _tickDeltaTime = 1f / tickRate;
        _accumulator = 0f;
    }

    public void Advance(float deltaTime, Action onTick)
    {
        _accumulator += deltaTime;

        var ticks = 0;
        while (_accumulator >= _tickDeltaTime)
        {
            if (ticks >= MaxTicksPerAdvance)
            {
                _accumulator = 0f;
                break;
            }

            _accumulator -= _tickDeltaTime;
            onTick();
            ticks++;
        }
    }
}
