using UnityEngine;

namespace Wire.Examples
{
    public readonly struct AmmoState
    {
        public readonly int Loaded, Reserve;
        public AmmoState(int loaded, int reserve) { Loaded = loaded; Reserve = reserve; }
    }
    public readonly struct Fire { }
    public readonly struct Reload { }
    public enum Shot { Fired, Empty }
    public enum Refill { Reloaded, Full, NoReserve }

    public sealed class Magazine : MonoBehaviour, IOutput<AmmoState>,
        IInput<Fire, Shot>, IInput<Reload, Refill>
    {
        private const int Capacity = 3;
        private int loaded = Capacity, reserve = 5;
        public AmmoState Read() => new AmmoState(loaded, reserve);

        public Shot Send(Fire request)
        {
            if (loaded == 0) return Shot.Empty;
            loaded--;
            return Shot.Fired;
        }

        public Refill Send(Reload request)
        {
            if (loaded == Capacity) return Refill.Full;
            if (reserve == 0) return Refill.NoReserve;
            int transfer = System.Math.Min(Capacity - loaded, reserve);
            loaded += transfer;
            reserve -= transfer;
            return Refill.Reloaded;
        }
    }
}
