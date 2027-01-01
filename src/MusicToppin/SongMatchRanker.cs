using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace MusicToppin;

/// <summary>
/// 搜索候选「歌名 + 歌手」本地加权重排与防错歌守卫（纯函数、零外部依赖、可离线单测）。
/// 解决平台搜索盲取第 1 条或原唱无版权时顺延播到翻唱/DJ/不同歌手同名曲的问题。
/// </summary>
internal static class SongMatchRanker
{
    internal sealed class ScoredItem<T>
    {
        public T Item;
        public int OriginalIndex;
        public double Score;
        public bool MatchedArtist;
        public bool HasUnmatchedToken;
    }

    internal sealed class ParsedQuery
    {
        public string Raw = "";
        public string Norm = "";
        public string Compact = "";
        public string[] Tokens = new string[0];
        public bool HasExplicitSplit;
        public string ExplicitLeft = "";
        public string ExplicitRight = "";
        public bool WantsCover;
        public bool WantsDj;
        public bool WantsInstrumental;
        public bool WantsLive;
    }

    private static readonly Regex BracketPattern = new Regex(
        @"\s*[\(\[（【《「『].*?[\)\]）】》」』]",
        RegexOptions.Compiled);

    private static readonly Regex ExplicitSepPattern = new Regex(
        @"\s+(?:-|–|—|/|\\|by)\s+|\s*[—–]\s*",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex CjkDashSplitPattern = new Regex(
        @"^([^\-]+?)-([^\-]+)$",
        RegexOptions.Compiled);

    private static readonly string[] CoverMarkers =
    {
        "翻唱", "cover", "翻弹", "翻奏", "吉他弹唱", "吉他版", "钢琴版", "八音盒", "口琴", "铃声", "片段", "试听", "女声版", "男声版", "女生版", "男生版", "烟嗓", "戏腔", "童声"
    };

    private static readonly string[] DjMarkers =
    {
        "dj版", "dj", "remix", "蹦迪", "电音版", "抖音", "热播版", "加速", "慢放", "升调", "降调", "nightcore", "sped up", "slowed", "0.8x", "0.9x", "1.2x", "1.25x"
    };

    private static readonly string[] InstrumentalMarkers =
    {
        "伴奏", "纯音乐", "无人声", "消音", "instrumental", "karaoke", "ktv", "off vocal", "inst."
    };

    private static readonly string[] LiveMarkers =
    {
        "live", "现场", "演唱会", "合唱版"
    };

    /// <summary>对任意平台的搜索候选做歌名/歌手相关性重排与错误歌手过滤。</summary>
    public static List<T> Rank<T>(string query, IList<T> candidates, Func<T, string> getName, Func<T, string> getArtist)
    {
        var result = new List<T>();
        if (candidates == null || candidates.Count == 0) return result;
        if (string.IsNullOrWhiteSpace(query))
        {
            for (var i = 0; i < candidates.Count; i++) result.Add(candidates[i]);
            return result;
        }

        var parsed = ParseQuery(query);
        var scored = new List<ScoredItem<T>>(candidates.Count);
        var anyMatchedArtist = false;

        for (var i = 0; i < candidates.Count; i++)
        {
            var item = candidates[i];
            if (item == null) continue;
            var s = ScoreCandidate(parsed, getName != null ? (getName(item) ?? "") : "", getArtist != null ? (getArtist(item) ?? "") : "", i, item);
            if (s.MatchedArtist) anyMatchedArtist = true;
            scored.Add(s);
        }

        if (scored.Count == 0) return result;

        // 1) 只要搜索结果中存在同时命中歌名+歌手的候选，就严格只保留命中歌手的候选：
        //    避免原唱在当前平台无版权/仅试听时，跳过原唱去播第 2、3 名的无关翻唱！
        if (anyMatchedArtist)
        {
            var filtered = new List<ScoredItem<T>>();
            for (var i = 0; i < scored.Count; i++)
            {
                if (scored[i].MatchedArtist) filtered.Add(scored[i]);
            }
            scored = filtered;
        }
        else if (parsed.HasExplicitSplit)
        {
            // 用户显式写了「歌名 - 歌手」或「歌名 / 歌手」，却没有任何一条命中歌手：
            // 仅放行整串恰好就是完整歌名（如本身含连字符的歌名）的候选，否则返回空让 Auto 回退另一平台
            var filtered = new List<ScoredItem<T>>();
            for (var i = 0; i < scored.Count; i++)
            {
                if (!scored[i].HasUnmatchedToken && scored[i].Score >= 130) filtered.Add(scored[i]);
            }
            scored = filtered;
        }
        else if (parsed.Tokens.Length >= 2)
        {
            // 空格分隔的多词查询（如「晴天 周杰伦」），即使平台搜出来全是翻唱、完全没返回周杰伦，
            // 如果候选既不包含「周杰伦」也不包含在歌名里且最终得分 < 20，也不要凑合播错歌，让 Auto 回退另一平台
            var filtered = new List<ScoredItem<T>>();
            for (var i = 0; i < scored.Count; i++)
            {
                if (!scored[i].HasUnmatchedToken || scored[i].Score >= 20) filtered.Add(scored[i]);
            }
            scored = filtered;
        }

        scored.Sort((a, b) =>
        {
            var cmp = b.Score.CompareTo(a.Score);
            return cmp != 0 ? cmp : a.OriginalIndex.CompareTo(b.OriginalIndex);
        });

        for (var i = 0; i < scored.Count; i++)
        {
            result.Add(scored[i].Item);
        }
        return result;
    }

    internal static ParsedQuery ParseQuery(string raw)
    {
        var q = new ParsedQuery { Raw = (raw ?? "").Trim() };
        var norm = NormalizeBasic(q.Raw);
        q.Norm = norm;
        q.Compact = Compact(norm);
        q.Tokens = SplitTokens(norm);

        var lowerRaw = ToHalfWidth(q.Raw).ToLowerInvariant();
        q.WantsCover = ContainsAnyMarker(lowerRaw, CoverMarkers);
        q.WantsDj = ContainsAnyMarker(lowerRaw, DjMarkers);
        q.WantsInstrumental = ContainsAnyMarker(lowerRaw, InstrumentalMarkers);
        q.WantsLive = ContainsAnyMarker(lowerRaw, LiveMarkers);

        // 显式分隔符：「歌名 - 歌手」「歌名 / 歌手」「歌名 by 歌手」
        var rawHalf = ToHalfWidth(q.Raw);
        var sepMatch = ExplicitSepPattern.Match(rawHalf);
        if (sepMatch.Success)
        {
            var left = rawHalf.Substring(0, sepMatch.Index).Trim();
            var right = rawHalf.Substring(sepMatch.Index + sepMatch.Length).Trim();
            if (left.Length > 0 && right.Length > 0)
            {
                q.HasExplicitSplit = true;
                q.ExplicitLeft = left;
                q.ExplicitRight = right;
            }
        }
        else
        {
            // 无空格紧凑横杠：「晴天-周杰伦」（至少一侧含非 ASCII 字符，避免误拆英文连字符词 lo-fi / x-ray）
            var dashMatch = CjkDashSplitPattern.Match(rawHalf);
            if (dashMatch.Success)
            {
                var left = dashMatch.Groups[1].Value.Trim();
                var right = dashMatch.Groups[2].Value.Trim();
                if (left.Length > 0 && right.Length > 0 && (HasNonAscii(left) || HasNonAscii(right)))
                {
                    q.HasExplicitSplit = true;
                    q.ExplicitLeft = left;
                    q.ExplicitRight = right;
                }
            }
        }

        return q;
    }

    private static ScoredItem<T> ScoreCandidate<T>(ParsedQuery q, string rawName, string rawArtist, int index, T item)
    {
        var nameHalf = ToHalfWidth(rawName ?? "");
        var artistHalf = ToHalfWidth(rawArtist ?? "");
        var normName = NormalizeBasic(nameHalf);
        var coreName = NormalizeBasic(StripBrackets(nameHalf));
        if (coreName.Length == 0) coreName = normName;
        var compactName = Compact(normName);
        var compactCore = Compact(coreName);

        var artistTokens = SplitArtists(artistHalf);
        var compactArtist = Compact(NormalizeBasic(artistHalf));

        // 1) 整串当歌名匹配
        var wholeTitleScore = ScoreTitleMatch(q.Norm, q.Compact, normName, coreName, compactName, compactCore);
        var wholeScore = wholeTitleScore * 1.5;

        // 2) 拆分（歌名 + 歌手）双向匹配
        var bestDualScore = -1.0;
        var bestArtistScore = 0.0;

        if (q.HasExplicitSplit)
        {
            TryEvalSplit(q.ExplicitLeft, q.ExplicitRight, normName, coreName, compactName, compactCore, artistTokens, compactArtist, ref bestDualScore, ref bestArtistScore);
            TryEvalSplit(q.ExplicitRight, q.ExplicitLeft, normName, coreName, compactName, compactCore, artistTokens, compactArtist, ref bestDualScore, ref bestArtistScore);
        }
        else if (q.Tokens.Length >= 2)
        {
            // 遍历所有连续两段切分，既支持「晴天 周杰伦」/「周杰伦 晴天」，也支持「I don't care Ed Sheeran」
            for (var cut = 1; cut < q.Tokens.Length; cut++)
            {
                var left = JoinTokens(q.Tokens, 0, cut);
                var right = JoinTokens(q.Tokens, cut, q.Tokens.Length);
                TryEvalSplit(left, right, normName, coreName, compactName, compactCore, artistTokens, compactArtist, ref bestDualScore, ref bestArtistScore);
                TryEvalSplit(right, left, normName, coreName, compactName, compactCore, artistTokens, compactArtist, ref bestDualScore, ref bestArtistScore);
            }
        }

        var matchedArtist = bestDualScore >= 0 && bestArtistScore >= 60;
        var baseScore = matchedArtist ? Math.Max(bestDualScore, wholeScore) : wholeScore;

        // 3) 多词查询但未命中歌手时，检查是否有显著词既不在歌名也不在歌手里（典型：搜「晴天 周杰伦」但结果是「晴天 - 路人甲」）
        var hasUnmatchedToken = false;
        if (!matchedArtist && (q.HasExplicitSplit || q.Tokens.Length >= 2))
        {
            var combined = compactName + "|" + compactArtist;
            if (q.HasExplicitSplit)
            {
                var cl = Compact(NormalizeBasic(q.ExplicitLeft));
                var cr = Compact(NormalizeBasic(q.ExplicitRight));
                var leftIn = cl.Length > 0 && combined.IndexOf(cl, StringComparison.Ordinal) >= 0;
                var rightIn = cr.Length > 0 && combined.IndexOf(cr, StringComparison.Ordinal) >= 0;
                if (!leftIn || !rightIn)
                {
                    hasUnmatchedToken = true;
                    baseScore -= 140;
                }
            }
            else
            {
                var missingCount = 0;
                for (var i = 0; i < q.Tokens.Length; i++)
                {
                    var tok = Compact(q.Tokens[i]);
                    if (tok.Length == 0) continue;
                    // 忽略用户主动输入的版本词（如 live / 翻唱），避免误判为缺失歌手
                    if (IsVariantWord(tok)) continue;
                    if (combined.IndexOf(tok, StringComparison.Ordinal) < 0)
                    {
                        // 至少 2 字符或中文单字才算显著缺失词
                        if (tok.Length >= 2 || HasNonAscii(tok)) missingCount++;
                    }
                }
                if (missingCount > 0)
                {
                    hasUnmatchedToken = true;
                    baseScore -= 140 * missingCount;
                }
            }
        }

        // 4) 非期望版本降权（若用户主动搜了该版本，反而小幅加权）
        var candLower = (nameHalf + " " + artistHalf).ToLowerInvariant();
        if (ContainsAnyMarker(candLower, InstrumentalMarkers))
            baseScore += q.WantsInstrumental ? 25 : -130;
        if (ContainsAnyMarker(candLower, CoverMarkers))
            baseScore += q.WantsCover ? 25 : -95;
        if (ContainsAnyMarker(candLower, DjMarkers))
            baseScore += q.WantsDj ? 25 : -90;
        if (ContainsAnyMarker(candLower, LiveMarkers))
            baseScore += q.WantsLive ? 25 : -35;

        // 5) 平台原始排序轻量保底（同质候选优先官方高排位版本）
        var rankTieBreaker = Math.Max(0, 12 - index);

        return new ScoredItem<T>
        {
            Item = item,
            OriginalIndex = index,
            Score = baseScore + rankTieBreaker,
            MatchedArtist = matchedArtist,
            HasUnmatchedToken = hasUnmatchedToken
        };
    }

    private static void TryEvalSplit(
        string titlePart, string artistPart,
        string normName, string coreName, string compactName, string compactCore,
        List<string> artistTokens, string compactArtist,
        ref double bestDualScore, ref double bestArtistScore)
    {
        var nt = NormalizeBasic(titlePart);
        var ct = Compact(nt);
        var na = NormalizeBasic(artistPart);
        var ca = Compact(na);
        if (ct.Length == 0 || ca.Length == 0) return;

        var aScore = ScoreArtistMatch(ca, artistTokens, compactArtist);
        if (aScore < 60) return;

        var tScore = ScoreTitleMatch(nt, ct, normName, coreName, compactName, compactCore);
        if (tScore < 55) return;

        var dual = tScore * 1.4 + aScore * 1.3 + 80;
        if (dual > bestDualScore)
        {
            bestDualScore = dual;
            bestArtistScore = aScore;
        }
    }

    private static double ScoreTitleMatch(
        string qNorm, string qCompact,
        string normName, string coreName, string compactName, string compactCore)
    {
        if (qCompact.Length == 0 || compactName.Length == 0) return 0;

        if (string.Equals(qCompact, compactName, StringComparison.Ordinal)) return 105;
        if (string.Equals(qCompact, compactCore, StringComparison.Ordinal)) return 100;

        if (compactCore.StartsWith(qCompact, StringComparison.Ordinal) || compactName.StartsWith(qCompact, StringComparison.Ordinal))
        {
            var ratio = (double)qCompact.Length / Math.Max(qCompact.Length, compactCore.Length);
            return 72 + 20 * ratio;
        }

        if (compactCore.IndexOf(qCompact, StringComparison.Ordinal) >= 0 || compactName.IndexOf(qCompact, StringComparison.Ordinal) >= 0)
        {
            var ratio = (double)qCompact.Length / Math.Max(qCompact.Length, compactCore.Length);
            return 52 + 24 * ratio;
        }

        if (qCompact.Length >= 2 && compactCore.Length >= 2 && qCompact.IndexOf(compactCore, StringComparison.Ordinal) >= 0)
        {
            var ratio = (double)compactCore.Length / qCompact.Length;
            return 45 + 30 * ratio;
        }

        // 多词英文歌名容错（如少了冠词/标点）
        var qToks = SplitTokens(qNorm);
        var cToks = SplitTokens(coreName);
        if (qToks.Length >= 2 && cToks.Length >= 2)
        {
            var matched = 0;
            for (var i = 0; i < qToks.Length; i++)
            {
                for (var j = 0; j < cToks.Length; j++)
                {
                    if (string.Equals(qToks[i], cToks[j], StringComparison.Ordinal))
                    {
                        matched++;
                        break;
                    }
                }
            }
            if (matched > 0)
            {
                var precision = (double)matched / cToks.Length;
                var recall = (double)matched / qToks.Length;
                return 75 * (0.6 * recall + 0.4 * precision);
            }
        }

        return 0;
    }

    private static double ScoreArtistMatch(string qArtistCompact, List<string> artistTokens, string compactArtist)
    {
        if (qArtistCompact.Length == 0 || (artistTokens.Count == 0 && compactArtist.Length == 0)) return 0;

        var best = 0.0;
        for (var i = 0; i < artistTokens.Count; i++)
        {
            var tok = artistTokens[i];
            if (tok.Length == 0) continue;
            if (string.Equals(qArtistCompact, tok, StringComparison.Ordinal)) return 100;
            if (qArtistCompact.Length >= 2 && tok.Length >= 2)
            {
                if (tok.IndexOf(qArtistCompact, StringComparison.Ordinal) >= 0)
                    best = Math.Max(best, 76 + 16 * ((double)qArtistCompact.Length / tok.Length));
                else if (qArtistCompact.IndexOf(tok, StringComparison.Ordinal) >= 0)
                    best = Math.Max(best, 68 + 16 * ((double)tok.Length / qArtistCompact.Length));
            }
        }

        if (best < 60 && qArtistCompact.Length >= 2 && compactArtist.IndexOf(qArtistCompact, StringComparison.Ordinal) >= 0)
        {
            best = Math.Max(best, 65);
        }

        return best;
    }

    internal static List<string> SplitArtists(string rawArtist)
    {
        var list = new List<string>();
        if (string.IsNullOrWhiteSpace(rawArtist)) return list;

        var half = ToHalfWidth(rawArtist);
        var parts = half.Split(new[] { '/', ',', '、', '&', ';', '；', '+' }, StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < parts.Length; i++)
        {
            var p = parts[i].Trim();
            if (p.Length == 0) continue;

            var fullCompact = Compact(NormalizeBasic(p));
            if (fullCompact.Length > 0 && !list.Contains(fullCompact)) list.Add(fullCompact);

            // 括号外主名 + 括号内别名（如「冯沁苑(买辣椒也用券)」→ 同时识别「冯沁苑」和「买辣椒也用券」）
            var outer = Compact(NormalizeBasic(StripBrackets(p)));
            if (outer.Length > 0 && !list.Contains(outer)) list.Add(outer);

            var matches = BracketPattern.Matches(p);
            for (var m = 0; m < matches.Count; m++)
            {
                var inner = matches[m].Value.Trim();
                if (inner.Length > 2)
                {
                    var innerCompact = Compact(NormalizeBasic(inner.Substring(1, inner.Length - 2)));
                    if (innerCompact.Length > 0 && !list.Contains(innerCompact)) list.Add(innerCompact);
                }
            }
        }

        return list;
    }

    internal static string StripBrackets(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        return BracketPattern.Replace(text, " ").Trim();
    }

    internal static string NormalizeBasic(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var half = ToHalfWidth(text).ToLowerInvariant();
        var sb = new StringBuilder(half.Length);
        var lastSpace = true;
        for (var i = 0; i < half.Length; i++)
        {
            var c = half[i];
            if (char.IsLetterOrDigit(c))
            {
                sb.Append(c);
                lastSpace = false;
            }
            else if (c == '\'' || c == '’')
            {
                // don't -> dont，避免拆成两个词
                continue;
            }
            else
            {
                if (!lastSpace)
                {
                    sb.Append(' ');
                    lastSpace = true;
                }
            }
        }
        return sb.ToString().Trim();
    }

    internal static string Compact(string norm)
    {
        if (string.IsNullOrEmpty(norm)) return "";
        var sb = new StringBuilder(norm.Length);
        for (var i = 0; i < norm.Length; i++)
        {
            var c = norm[i];
            if (char.IsLetterOrDigit(c)) sb.Append(c);
        }
        return sb.ToString();
    }

    private static string[] SplitTokens(string norm)
    {
        if (string.IsNullOrWhiteSpace(norm)) return new string[0];
        return norm.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
    }

    private static string JoinTokens(string[] tokens, int start, int endExclusive)
    {
        if (endExclusive - start == 1) return tokens[start];
        var sb = new StringBuilder();
        for (var i = start; i < endExclusive; i++)
        {
            if (i > start) sb.Append(' ');
            sb.Append(tokens[i]);
        }
        return sb.ToString();
    }

    private static string ToHalfWidth(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var sb = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\u3000') sb.Append(' ');
            else if (c >= 0xFF01 && c <= 0xFF5E) sb.Append((char)(c - 0xFEE0));
            else sb.Append(c);
        }
        return sb.ToString();
    }

    private static bool HasNonAscii(string s)
    {
        for (var i = 0; i < s.Length; i++)
        {
            if (s[i] > 127) return true;
        }
        return false;
    }

    private static bool ContainsAnyMarker(string lowerText, string[] markers)
    {
        if (string.IsNullOrEmpty(lowerText)) return false;
        for (var i = 0; i < markers.Length; i++)
        {
            var m = markers[i];
            var idx = lowerText.IndexOf(m, StringComparison.Ordinal);
            while (idx >= 0)
            {
                // 纯 ASCII 短词（如 dj / live / ktv / cover）要求词边界，避免误伤包含 dj/live 的正常英文单词（如 alive / olive / discover）
                if (!IsAsciiWord(m) || HasAsciiWordBoundary(lowerText, idx, m.Length))
                    return true;
                idx = lowerText.IndexOf(m, idx + m.Length, StringComparison.Ordinal);
            }
        }
        return false;
    }

    private static bool IsVariantWord(string compactTok)
    {
        return ContainsAnyMarker(compactTok, CoverMarkers) ||
               ContainsAnyMarker(compactTok, DjMarkers) ||
               ContainsAnyMarker(compactTok, InstrumentalMarkers) ||
               ContainsAnyMarker(compactTok, LiveMarkers);
    }

    private static bool IsAsciiWord(string s)
    {
        for (var i = 0; i < s.Length; i++)
        {
            var c = s[i];
            if (!((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == ' ' || c == '.')) return false;
        }
        return true;
    }

    private static bool HasAsciiWordBoundary(string text, int start, int length)
    {
        var beforeOk = start == 0 || !IsAsciiLetter(text[start - 1]);
        var afterIdx = start + length;
        var afterOk = afterIdx >= text.Length || !IsAsciiLetter(text[afterIdx]);
        return beforeOk && afterOk;
    }

    private static bool IsAsciiLetter(char c)
    {
        return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');
    }
}
