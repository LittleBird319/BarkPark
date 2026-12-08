// Bark Park - the order of posts in the list: newest on top (the usual way) or newest at the bottom.

using System.Collections;
using System.Collections.Generic;

namespace BarkPark
{
    public static class Order
    {
        /// <summary>
        /// Puts a batch from the server (always newest first) into the list. "older" says the batch is older
        /// than everything already there; otherwise it is newer.
        /// </summary>
        public static void Add<T>(IList list, IList<T> newestFirst, bool older, bool newestAtBottom)
        {
            bool atEnd = older != newestAtBottom;
            for (int i = 0; i < newestFirst.Count; i++)
            {
                object item = newestFirst[newestAtBottom ? newestFirst.Count - 1 - i : i];
                if (atEnd) list.Add(item); else list.Insert(i, item);
            }
        }

        public static int Newest(int count, bool newestAtBottom) { return count == 0 ? -1 : newestAtBottom ? count - 1 : 0; }
        public static int Oldest(int count, bool newestAtBottom) { return Newest(count, !newestAtBottom); }
    }
}
