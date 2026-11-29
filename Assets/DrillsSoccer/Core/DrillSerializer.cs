using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;

namespace DrillsSoccer.Core
{
    public class DrillFormatException : Exception
    {
        public IReadOnlyList<string> Errors { get; }

        public DrillFormatException(IReadOnlyList<string> errors)
            : base("Invalid drill: " + string.Join("; ", errors))
        {
            Errors = errors;
        }

        public DrillFormatException(string error) : this(new[] { error }) { }
    }

    /// <summary>Reads and writes drills as JSON, checks the format version and validates content.</summary>
    public static class DrillSerializer
    {
        /// <summary>The format version this app writes. Older versions are migrated on load;
        /// newer versions are rejected so an old app never silently mangles a newer drill.</summary>
        public const int CurrentFormatVersion = 1;

        static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            NullValueHandling = NullValueHandling.Ignore,
            MissingMemberHandling = MissingMemberHandling.Ignore,
            ContractResolver = new DefaultContractResolver { NamingStrategy = new CamelCaseNamingStrategy() },
            Converters = { new StringEnumConverter(new CamelCaseNamingStrategy()) }
        };

        public static string ToJson(Drill drill)
        {
            if (drill == null) throw new ArgumentNullException(nameof(drill));
            return JsonConvert.SerializeObject(drill, Settings);
        }

        /// <summary>Parses, migrates and validates a drill. Throws <see cref="DrillFormatException"/> when invalid.</summary>
        public static Drill FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new DrillFormatException("JSON is empty.");

            JObject root;
            try
            {
                root = JObject.Parse(json);
            }
            catch (JsonException e)
            {
                throw new DrillFormatException("JSON could not be read: " + e.Message);
            }

            JToken versionToken = root["formatVersion"];
            if (versionToken == null || versionToken.Type != JTokenType.Integer)
                throw new DrillFormatException("formatVersion is missing or not a whole number.");

            int version = versionToken.Value<int>();
            if (version < 1)
                throw new DrillFormatException($"formatVersion {version} is not valid.");
            if (version > CurrentFormatVersion)
                throw new DrillFormatException(
                    $"This drill uses format {version}, but this app understands up to {CurrentFormatVersion}. Please update the app.");

            Migrate(root, version);

            Drill drill;
            try
            {
                drill = root.ToObject<Drill>(JsonSerializer.Create(Settings));
            }
            catch (JsonException e)
            {
                throw new DrillFormatException("Drill content is malformed: " + e.Message);
            }

            List<string> errors = Validate(drill);
            if (errors.Count > 0) throw new DrillFormatException(errors);
            return drill;
        }

        /// <summary>Upgrades older JSON in place, one version at a time.</summary>
        static void Migrate(JObject root, int fromVersion)
        {
            // Example for the future:
            // if (fromVersion < 2) { /* rename or add fields */ fromVersion = 2; }
            root["formatVersion"] = CurrentFormatVersion;
        }

        /// <summary>Returns a list of human readable problems. Empty means the drill is valid.</summary>
        public static List<string> Validate(Drill drill)
        {
            var errors = new List<string>();
            if (drill == null)
            {
                errors.Add("Drill is null.");
                return errors;
            }

            if (string.IsNullOrWhiteSpace(drill.id)) errors.Add("id is required.");
            if (string.IsNullOrWhiteSpace(drill.title)) errors.Add("title is required.");

            DrillSetup setup = drill.setup;
            if (setup == null)
            {
                errors.Add("setup is required.");
                return errors;
            }

            if (setup.pitch == null || setup.pitch.width <= 0 || setup.pitch.length <= 0)
                errors.Add("pitch width and length must be greater than 0.");

            var playerIds = new HashSet<string>();
            if (setup.players == null || setup.players.Count == 0)
            {
                errors.Add("setup needs at least one player.");
            }
            else
            {
                for (int i = 0; i < setup.players.Count; i++)
                {
                    PlayerDef p = setup.players[i];
                    if (p == null || string.IsNullOrWhiteSpace(p.id))
                        errors.Add($"player #{i + 1} needs an id.");
                    else if (!playerIds.Add(p.id))
                        errors.Add($"player id '{p.id}' is used twice.");
                }
            }

            if (setup.objects != null)
            {
                var objectIds = new HashSet<string>();
                foreach (FieldObjectDef o in setup.objects)
                {
                    if (o == null) { errors.Add("objects contains an empty entry."); continue; }
                    if (!string.IsNullOrEmpty(o.id) && !objectIds.Add(o.id))
                        errors.Add($"object id '{o.id}' is used twice.");
                }
            }

            if (setup.ball != null && !string.IsNullOrEmpty(setup.ball.ownerId) && !playerIds.Contains(setup.ball.ownerId))
                errors.Add($"ball owner '{setup.ball.ownerId}' is not a player.");

            if (drill.steps == null)
            {
                errors.Add("steps is required (it can be empty).");
                return errors;
            }

            for (int s = 0; s < drill.steps.Count; s++)
            {
                DrillStep step = drill.steps[s];
                string where = $"step {s + 1}";
                if (step == null || step.actions == null || step.actions.Count == 0)
                {
                    errors.Add($"{where} has no actions.");
                    continue;
                }

                var busy = new HashSet<string>();
                for (int a = 0; a < step.actions.Count; a++)
                {
                    DrillAction action = step.actions[a];
                    string at = $"{where}, action {a + 1}";
                    if (action == null) { errors.Add($"{at} is empty."); continue; }

                    if (string.IsNullOrEmpty(action.playerId) || !playerIds.Contains(action.playerId))
                        errors.Add($"{at}: player '{action.playerId}' does not exist.");
                    else if (!busy.Add(action.playerId))
                        errors.Add($"{at}: player '{action.playerId}' already has an action in this step.");

                    if (action.type == ActionType.Pass)
                    {
                        if (string.IsNullOrEmpty(action.toPlayerId) || !playerIds.Contains(action.toPlayerId))
                            errors.Add($"{at}: pass receiver '{action.toPlayerId}' does not exist.");
                        else if (action.toPlayerId == action.playerId)
                            errors.Add($"{at}: a player cannot pass to themselves.");
                    }

                    if (action.delaySeconds < 0) errors.Add($"{at}: delaySeconds cannot be negative.");
                    if (action.durationSeconds < 0) errors.Add($"{at}: durationSeconds cannot be negative.");
                    if (action.speed < 0) errors.Add($"{at}: speed cannot be negative.");
                }
            }

            return errors;
        }
    }
}
