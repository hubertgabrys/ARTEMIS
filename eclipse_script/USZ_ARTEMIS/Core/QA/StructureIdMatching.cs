using System;
using System.Collections.Generic;
using System.Linq;

namespace USZ_ARTEMIS.Core.QA
{
    public enum StructureIdMatchStatus
    {
        NotFound,
        Matched,
        Ambiguous
    }

    public sealed class StructureIdMatch<T>
    {
        internal StructureIdMatch(StructureIdMatchStatus status, T match = default)
        {
            Status = status;
            Match = match;
        }

        public StructureIdMatchStatus Status { get; }
        public T Match { get; }
    }

    public static class StructureIdMatching
    {
        /// <summary>
        /// Finds the candidate whose ID equals <paramref name="id"/> ignoring case. A single exact-case
        /// match wins over case-only matches; any other multiple match is reported as ambiguous.
        /// </summary>
        public static StructureIdMatch<T> FindById<T>(IEnumerable<T> candidates, string id, Func<T, string> getId)
        {
            if (candidates == null)
                throw new ArgumentNullException(nameof(candidates));
            if (getId == null)
                throw new ArgumentNullException(nameof(getId));

            var matches = candidates
                .Where(candidate => string.Equals(getId(candidate), id, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (matches.Count == 0)
                return new StructureIdMatch<T>(StructureIdMatchStatus.NotFound);
            if (matches.Count == 1)
                return new StructureIdMatch<T>(StructureIdMatchStatus.Matched, matches[0]);

            var exactMatches = matches
                .Where(candidate => string.Equals(getId(candidate), id, StringComparison.Ordinal))
                .ToList();
            return exactMatches.Count == 1
                ? new StructureIdMatch<T>(StructureIdMatchStatus.Matched, exactMatches[0])
                : new StructureIdMatch<T>(StructureIdMatchStatus.Ambiguous);
        }
    }
}
