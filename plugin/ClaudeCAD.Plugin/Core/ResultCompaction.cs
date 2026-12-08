using System;
using System.Collections.Generic;
using System.Linq;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// Shorter results for the reading tools (docs/ke-hoach-giam-token-dot-4.md, T4): every result stays in the chat
    /// history and is read again by every later request. Summaries only: get_entity keeps full precision, snaps
    /// compute from the objects themselves, and a cut list always says how much is left and how to get it.
    /// </summary>
    public static class ResultCompaction
    {
        /// <summary>Layers listed by size in get_drawing_info / count_entities; the rest are summed in one line.</summary>
        public const int TopLayers = 30;
        /// <summary>Attribute tags listed per block definition (the count is always given).</summary>
        public const int MaxTags = 8;
        public const int MaxDescription = 80;

        /// <summary>Default values list_layers leaves out (said once in the result).</summary>
        public const string LayerDefaults =
            "Fields at their default are left out: on, not frozen, not locked, plottable, not current, linetype Continuous, lineweight default.";

        // ------------------------------------------------------------------ list_entities

        /// <summary>
        /// Rounds an entity summary for list_entities: coordinates, lengths, radii, heights and angles to 0.1, areas to
        /// whole mm², ratios / scales / unit directions to 0.0001. Integers, strings and booleans are kept.
        /// </summary>
        public static Dictionary<string, object> RoundSummary(Dictionary<string, object> d)
        {
            foreach (var k in d.Keys.ToList()) d[k] = RoundValue(k, d[k]);
            return d;
        }

        private static object RoundValue(string key, object v)
        {
            int digits = key == "area" ? 0 : key == "ratio" || key == "scale" || key == "direction" ? 4 : 1;
            switch (v)
            {
                case double x: return Math.Round(x, digits, MidpointRounding.AwayFromZero);
                case List<object> l: return l.Select(o => RoundValue(key, o)).ToList();
                case Dictionary<string, object> sub: return RoundSummary(sub);
                default: return v;
            }
        }

        /// <summary>"Only 50 of 340 returned (290 more): …" — never lets a cut list look complete.</summary>
        public static string MoreNote(int returned, int total, int offset) =>
            $"Only {returned} of {total} returned ({total - offset - returned} more). Use offset={offset + returned} for the next page, a larger limit (max 2000), or narrow the filter.";

        // ------------------------------------------------------------------ list_layers

        /// <summary>One layer of list_layers without its default fields (name, color, linetype… stay when not default).</summary>
        public static Dictionary<string, object> Layer(Dictionary<string, object> d)
        {
            void DropIf(string k, Func<object, bool> isDefault)
            {
                if (d.TryGetValue(k, out var v) && isDefault(v)) d.Remove(k);
            }
            DropIf("on", v => v is bool b && b);
            DropIf("frozen", v => v is bool b && !b);
            DropIf("locked", v => v is bool b && !b);
            DropIf("plottable", v => v is bool b && b);
            DropIf("current", v => v is bool b && !b);
            DropIf("linetype", v => v is string s && s.Equals("Continuous", StringComparison.OrdinalIgnoreCase));
            DropIf("lineweight", v => v is string s && s == "default");
            return d;
        }

        // ------------------------------------------------------------------ by_layer tables

        /// <summary>
        /// The <see cref="TopLayers"/> largest layers (by count, then name), and for the rest one line
        /// {"layers": n, "entities": sum, "note": how to get them all}; more = null when nothing was cut.
        /// </summary>
        public static Dictionary<string, object> Top(IDictionary<string, int> counts, out Dictionary<string, object> more, string howToGetAll)
        {
            var ordered = counts.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase).ToList();
            var top = ordered.Take(TopLayers).ToDictionary(kv => kv.Key, kv => (object)kv.Value);
            more = null;
            if (ordered.Count > TopLayers)
            {
                var rest = ordered.Skip(TopLayers).ToList();
                more = new Dictionary<string, object>
                {
                    ["layers"] = rest.Count,
                    ["entities"] = rest.Sum(kv => kv.Value),
                    ["note"] = $"{TopLayers} of {ordered.Count} layers listed (the largest); {rest.Count} more with {rest.Sum(kv => kv.Value)} objects. {howToGetAll}",
                };
            }
            return top;
        }

        // ------------------------------------------------------------------ list_block_defs

        /// <summary>
        /// One block definition: name, entities, references (0 = unused), dynamic / xref flags are kept; more than
        /// <see cref="MaxTags"/> attribute tags are cut (attribute_count then gives the number), the description to
        /// <see cref="MaxDescription"/> characters.
        /// </summary>
        public static Dictionary<string, object> Block(Dictionary<string, object> d)
        {
            if (d.TryGetValue("attribute_tags", out var t) && t is List<object> tags && tags.Count > MaxTags)
            {
                d["attribute_count"] = tags.Count; // only when the list is cut
                d["attribute_tags"] = tags.Take(MaxTags).ToList();
            }
            if (d.TryGetValue("description", out var desc) && desc is string s && s.Length > MaxDescription)
                d["description"] = s.Substring(0, MaxDescription - 1) + "…";
            return d;
        }
    }
}
