using System.Text.RegularExpressions;

namespace SmartTodoList.Services
{
    public class IntentDefinition
    {
        public IntentType Intent { get; set; }
        public List<string> Patterns { get; set; } = new();
        public double Weight { get; set; }
    }

    public class IntentDetectionService : IIntentDetectionService
    {
        private readonly List<IntentDefinition> _definitions = new()
        {
            new IntentDefinition 
            { 
                Intent = IntentType.Create, 
                Patterns = new() { @"\b(add|create|new|remind|remember|todo|task)\b" }, 
                Weight = 0.5 
            },
            new IntentDefinition 
            { 
                Intent = IntentType.Delete, 
                Patterns = new() { @"\b(delete|remove|destroy|discard|erase)\b" }, 
                Weight = 0.6 
            },
            new IntentDefinition 
            { 
                Intent = IntentType.Complete, 
                Patterns = new() { @"\b(complete|finish|done|check|mark|resolve|tick)\b" }, 
                Weight = 0.5 
            },
            new IntentDefinition 
            { 
                Intent = IntentType.List, 
                Patterns = new() { @"\b(show|list|get|view|find|display|what)\b" }, 
                Weight = 0.4 
            },
            new IntentDefinition 
            { 
                Intent = IntentType.Cancel, 
                Patterns = new() { @"\b(cancel|stop|nevermind|forget|back|exit)\b" }, 
                Weight = 0.8 
            },
            new IntentDefinition 
            { 
                Intent = IntentType.Undo, 
                Patterns = new() { @"\b(undo|revert|back|change|mistake)\b" }, 
                Weight = 0.7 
            },
            new IntentDefinition 
            { 
                Intent = IntentType.Help, 
                Patterns = new() { @"\b(help|what can you do|how|guide)\b" }, 
                Weight = 0.9 
            },
            new IntentDefinition
            {
                Intent = IntentType.ClearCompleted,
                Patterns = new() { @"\b(clear completed|delete completed|purge completed|sweep completed)\b" },
                Weight = 0.8
            },
            new IntentDefinition
            {
                Intent = IntentType.CreateEvent,
                Patterns = new() { @"\b(add event|create event|new event|schedule event|add schedule|create schedule)\b" },
                Weight = 0.8
            },
            new IntentDefinition
            {
                Intent = IntentType.ListEvents,
                Patterns = new() { @"\b(show events|list events|get events|view events|schedules|calendar)\b" },
                Weight = 0.7
            },
            new IntentDefinition
            {
                Intent = IntentType.DeleteEvent,
                Patterns = new() { @"\b(delete event|remove event|cancel event|discard event|delete schedule|remove schedule)\b" },
                Weight = 0.8
            },
            new IntentDefinition
            {
                Intent = IntentType.SetTheme,
                Patterns = new() 
                { 
                    @"\b(set theme|change theme|use theme|switch theme|toggle theme|dark mode|light mode)\b",
                    @"\b(theme|mode)\b.*\b(dark|light)\b",
                    @"\b(dark|light)\b.*\b(theme|mode)\b",
                    @"\b(turn|switch|change|set|toggle)\b.*\b(theme|mode)\b",
                    @"\b(make|go)\b.*\b(dark|light)\b",
                    @"\b(change|switch|go|turn|make)\s+(to\s+)?(dark|light)\b"
                },
                Weight = 0.9
            },
            new IntentDefinition
            {
                Intent = IntentType.GetAlerts,
                Patterns = new() { @"\b(show alerts|list alerts|get alerts|view alerts|notifications|any alerts)\b" },
                Weight = 0.8
            }
        };

        public Task<IntentScore> DetectIntentAsync(string input, string? pendingIntent = null)
        {
            var scores = new Dictionary<IntentType, double>();
            var signals = new Dictionary<IntentType, List<string>>();

            foreach (var type in Enum.GetValues<IntentType>())
            {
                scores[type] = 0.0;
                signals[type] = new List<string>();
            }

            // 1. Contextual Boosting (if we are in a multi-turn conversation)
            if (!string.IsNullOrEmpty(pendingIntent) && Enum.TryParse<IntentType>(pendingIntent, out var pending))
            {
                scores[pending] += 0.3;
                signals[pending].Add("Context: Pending conversation");
            }

            // 2. Pattern Matching
            foreach (var def in _definitions)
            {
                foreach (var pattern in def.Patterns)
                {
                    if (Regex.IsMatch(input, pattern, RegexOptions.IgnoreCase))
                    {
                        scores[def.Intent] += def.Weight;
                        signals[def.Intent].Add($"Match: {pattern}");
                    }
                }
            }

            // 3. Negation Detection (Penalty)
            var negationRegex = @"\b(not|don't|dont|shouldn't|stop)\b";
            if (Regex.IsMatch(input, negationRegex, RegexOptions.IgnoreCase))
            {
                // Penalize destructive intents if negation is found
                scores[IntentType.Delete] -= 0.8;
                scores[IntentType.Complete] -= 0.4;
                scores[IntentType.DeleteEvent] -= 0.8;
                scores[IntentType.ClearCompleted] -= 0.8;
                signals[IntentType.Delete].Add("Negation detected");
                signals[IntentType.Complete].Add("Negation detected");
                
                // Boost Cancel intent
                scores[IntentType.Cancel] += 0.5;
                signals[IntentType.Cancel].Add("Negation boosted cancel");
            }

            // 4. Determine Best Match
            var best = scores.OrderByDescending(x => x.Value).FirstOrDefault();
            
            // If best score is too low, default to Create intent so that any arbitrary input format creates a task
            if (best.Value < 0.4)
            {
                return Task.FromResult(new IntentScore
                {
                    Intent = IntentType.Create,
                    Confidence = 0.5,
                    Signals = new List<string> { "Default fallback to task creation" }
                });
            }

            return Task.FromResult(new IntentScore
            {
                Intent = best.Key,
                Confidence = Math.Min(best.Value, 1.0),
                Signals = signals[best.Key]
            });
        }
    }
}
