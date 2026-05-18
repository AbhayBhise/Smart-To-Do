namespace SmartTodoList.Services
{
    public static class FuzzyMatcher
    {
        public static double GetSimilarity(string s, string t)
        {
            if (string.IsNullOrEmpty(s) || string.IsNullOrEmpty(t)) return 0;
            
            s = s.ToLowerInvariant();
            t = t.ToLowerInvariant();

            // 1. Exact Match Boost
            if (s == t) return 1.0;
            if (t.Contains(s) || s.Contains(t)) return 0.8;

            // 2. Token Overlap
            var sTokens = s.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var tTokens = t.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var overlap = sTokens.Intersect(tTokens).Count();
            double tokenScore = (double)overlap / Math.Max(sTokens.Length, tTokens.Length);

            // 3. Levenshtein Distance
            int editDistance = ComputeLevenshteinDistance(s, t);
            double levenshteinScore = 1.0 - ((double)editDistance / Math.Max(s.Length, t.Length));

            // Weighted average
            return (tokenScore * 0.6) + (levenshteinScore * 0.4);
        }

        private static int ComputeLevenshteinDistance(string s, string t)
        {
            int n = s.Length;
            int m = t.Length;
            int[,] d = new int[n + 1, m + 1];

            if (n == 0) return m;
            if (m == 0) return n;

            for (int i = 0; i <= n; d[i, 0] = i++) { }
            for (int j = 0; j <= m; d[0, j] = j++) { }

            for (int i = 1; i <= n; i++)
            {
                for (int j = 1; j <= m; j++)
                {
                    int cost = (t[j - 1] == s[i - 1]) ? 0 : 1;
                    d[i, j] = Math.Min(
                        Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1),
                        d[i - 1, j - 1] + cost);
                }
            }
            return d[n, m];
        }
    }
}
