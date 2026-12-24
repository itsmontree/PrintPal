namespace HpM1132Studio.Core.Services;

public static class PageRangeParser
{
    /// <summary>
    /// Parses a 1-based page range string such as "", "all", "1-5, 8, 10-12" into an ordered list of page numbers.
    /// </summary>
    public static IReadOnlyList<int> Parse(string? rangeText, int totalPages)
    {
        if (totalPages <= 0)
            throw new ArgumentOutOfRangeException(nameof(totalPages), "Total pages must be positive.");

        if (string.IsNullOrWhiteSpace(rangeText) ||
            rangeText.Trim().Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            return Enumerable.Range(1, totalPages).ToArray();
        }

        var result = new List<int>();
        var tokens = rangeText.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        foreach (var token in tokens)
        {
            if (token.Contains('-', StringComparison.Ordinal))
            {
                var parts = token.Split('-', StringSplitOptions.TrimEntries);
                if (parts.Length != 2 ||
                    !int.TryParse(parts[0], out int start) ||
                    !int.TryParse(parts[1], out int end))
                {
                    throw new FormatException($"Invalid page range token: '{token}'.");
                }

                if (start < 1 || end < 1 || start > totalPages || end > totalPages)
                {
                    throw new ArgumentOutOfRangeException(nameof(rangeText),
                        $"Page range '{token}' is outside 1..{totalPages}.");
                }

                if (start <= end)
                {
                    for (int p = start; p <= end; p++)
                        result.Add(p);
                }
                else
                {
                    for (int p = start; p >= end; p--)
                        result.Add(p);
                }
            }
            else
            {
                if (!int.TryParse(token, out int page))
                    throw new FormatException($"Invalid page number: '{token}'.");

                if (page < 1 || page > totalPages)
                {
                    throw new ArgumentOutOfRangeException(nameof(rangeText),
                        $"Page '{page}' is outside 1..{totalPages}.");
                }

                result.Add(page);
            }
        }

        if (result.Count == 0)
            throw new FormatException("No pages specified.");

        return result;
    }
}
