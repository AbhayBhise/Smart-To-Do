using Microsoft.Recognizers.Text;
using Microsoft.Recognizers.Text.DateTime;
using Microsoft.Recognizers.Text.Number;
using SmartTodoList.Models;

namespace SmartTodoList.Services
{
    public class EntityExtractionService : IEntityExtractionService
    {
        private const string DefaultCulture = Microsoft.Recognizers.Text.Culture.English;

        public Task<List<ExtractedEntity>> ExtractEntitiesAsync(string input)
        {
            var entities = new List<ExtractedEntity>();

            // 1. Extract Date and Time
            var dateTimeResults = DateTimeRecognizer.RecognizeDateTime(input, DefaultCulture);
            foreach (var result in dateTimeResults)
            {
                if (result.Resolution.TryGetValue("values", out var valuesObj) && valuesObj is List<Dictionary<string, string>> values)
                {
                    foreach (var val in values)
                    {
                        if (val.TryGetValue("value", out var dateValue) && DateTime.TryParse(dateValue, out var dt))
                        {
                            entities.Add(new ExtractedEntity
                            {
                                Type = "DateTime",
                                Value = dt,
                                RawText = result.Text,
                                StartIndex = result.Start,
                                EndIndex = result.End
                            });
                            break; 
                        }
                    }
                }
            }

            // 2. Extract Numbers
            var numberResults = NumberRecognizer.RecognizeNumber(input, DefaultCulture);
            foreach (var result in numberResults)
            {
                if (result.Resolution.TryGetValue("value", out var val))
                {
                    entities.Add(new ExtractedEntity
                    {
                        Type = "Number",
                        Value = val,
                        RawText = result.Text,
                        StartIndex = result.Start,
                        EndIndex = result.End
                    });
                }
            }

            // 3. Extract Priority Keywords (Deterministic)
            var priorityKeywords = new Dictionary<string, Priority>
            {
                { "urgent", Priority.High },
                { "critical", Priority.High },
                { "high", Priority.High },
                { "important", Priority.Medium },
                { "medium", Priority.Medium },
                { "soon", Priority.Medium },
                { "low", Priority.Low },
                { "whenever", Priority.Low }
            };

            foreach (var kw in priorityKeywords)
            {
                int index = input.IndexOf(kw.Key, StringComparison.OrdinalIgnoreCase);
                while (index != -1)
                {
                    entities.Add(new ExtractedEntity
                    {
                        Type = "Priority",
                        Value = kw.Value,
                        RawText = kw.Key,
                        StartIndex = index,
                        EndIndex = index + kw.Key.Length - 1
                    });
                    index = input.IndexOf(kw.Key, index + 1, StringComparison.OrdinalIgnoreCase);
                }
            }

            // 4. Extract Category Keywords
            var categoryKeywords = new[] { "Work", "Personal", "Education", "Shopping", "Health", "Finance" };
            foreach (var cat in categoryKeywords)
            {
                int index = input.IndexOf(cat, StringComparison.OrdinalIgnoreCase);
                while (index != -1)
                {
                    entities.Add(new ExtractedEntity
                    {
                        Type = "Category",
                        Value = cat,
                        RawText = cat,
                        StartIndex = index,
                        EndIndex = index + cat.Length - 1
                    });
                    index = input.IndexOf(cat, index + 1, StringComparison.OrdinalIgnoreCase);
                }
            }

            // 5. Extract Title (Masking Method - NOW UNBREAKABLE)
            var mask = new bool[input.Length];

            foreach (var entity in entities)
            {
                for (int i = entity.StartIndex; i <= entity.EndIndex && i < input.Length; i++)
                {
                    mask[i] = true;
                }
            }

            var titleBuilder = new System.Text.StringBuilder();
            for (int i = 0; i < input.Length; i++)
            {
                if (!mask[i]) titleBuilder.Append(input[i]);
                else if (titleBuilder.Length > 0 && titleBuilder[titleBuilder.Length - 1] != ' ') titleBuilder.Append(' ');
            }

            var cleanInput = titleBuilder.ToString();

            // 6. Clean up command keywords
            var commandKeywords = new[] { "add ", "create ", "new ", "todo ", "task ", "please ", "show ", "list ", "delete ", "remove ", "complete ", "done ", "remind me to ", "set ", "put " };
            foreach (var cmd in commandKeywords)
            {
                var escapedCmd = System.Text.RegularExpressions.Regex.Escape(cmd);
                // Use regex with word boundaries to avoid partial matches
                cleanInput = System.Text.RegularExpressions.Regex.Replace(cleanInput, "\\b" + escapedCmd, "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            }

            cleanInput = System.Text.RegularExpressions.Regex.Replace(cleanInput, "\\s+", " ").Trim();

            if (!string.IsNullOrWhiteSpace(cleanInput))
            {
                cleanInput = cleanInput.Trim(',', '.', '!', '?', ' ');
                
                entities.Add(new ExtractedEntity
                {
                    Type = "Title",
                    Value = cleanInput,
                    RawText = cleanInput,
                    StartIndex = -1, // Title is composite
                    EndIndex = -1
                });
            }

            return Task.FromResult(entities);
        }
    }
}
