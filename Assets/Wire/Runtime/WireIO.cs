namespace Wire
{
    public interface IOutput<out T> { T Read(); }
    public interface IInput<in T, out TResult> { TResult Send(T request); }

    public static class WireIO
    {
        public static bool TryRead<T>(this Wire<IOutput<T>> wire, out T value)
        {
            if (wire != null && wire.TryGet(out var source))
            { value = source.Read(); return true; }
            value = default; return false;
        }

        public static bool TrySend<T,R>(this Wire<IInput<T,R>> wire, T request, out R result)
        {
            if (wire != null && wire.TryGet(out var receiver))
            { result = receiver.Send(request); return true; }
            result = default; return false;
        }

        public static bool TryRead<T>(this WireLink link, out T value, ulong? id = null)
        {
            if (link != null && link.TryGet(out IOutput<T> source, id))
            { value = source.Read(); return true; }
            value = default; return false;
        }

        public static bool TrySend<T,R>(this WireLink link, T request, out R result, ulong? id = null)
        {
            if (link != null && link.TryGet(out IInput<T,R> receiver, id))
            { result = receiver.Send(request); return true; }
            result = default; return false;
        }
    }
}
