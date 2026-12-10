using System;
using System.Collections.Generic;
using System.Linq;

namespace MFAAvalonia.Extensions.MaaFW;

internal static class TaskRequestRebinding
{
    public static List<T> Rebind<T>(
        IEnumerable<T> requested,
        IReadOnlyCollection<T> original,
        IEnumerable<T> refreshed,
        Func<T, string?> name,
        bool keepStandalone) where T : class
    {
        var refreshedByName = refreshed.ToLookup(name);
        var result = new List<T>();
        foreach (var task in requested)
        {
            var taskName = name(task);
            var originalMatches = original.Where(item => name(item) == taskName).ToList();
            var occurrence = originalMatches.FindIndex(item => ReferenceEquals(item, task));
            if (occurrence >= 0)
            {
                var replacement = refreshedByName[taskName].ElementAtOrDefault(occurrence);
                if (replacement != null)
                    result.Add(replacement);
            }
            else if (keepStandalone)
            {
                // Tool pages supply an isolated task with its own pipeline override.
                result.Add(task);
            }
        }
        return result;
    }
}
