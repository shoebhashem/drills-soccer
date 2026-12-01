using System.Collections.Generic;
using DrillsSoccer.Core;
using UnityEngine;

namespace DrillsSoccer.Runtime
{
    /// <summary>The official drills shipped inside the app (Assets/Resources/Drills), in library order.</summary>
    public static class OfficialDrills
    {
        public static readonly string[] ResourcePaths =
        {
            "Drills/sample-passing-triangle",
            "Drills/official-square-passing",
            "Drills/official-wall-pass",
            "Drills/official-y-pattern",
            "Drills/official-dribble-gates",
            "Drills/official-rondo-3v1"
        };

        /// <summary>Loads every official drill. A broken file is logged and skipped so one bad drill
        /// never takes the whole library down (tests make sure none is broken).</summary>
        public static List<Drill> LoadAll()
        {
            var drills = new List<Drill>();
            foreach (string path in ResourcePaths)
            {
                var asset = Resources.Load<TextAsset>(path);
                if (asset == null)
                {
                    Debug.LogError($"Official drill '{path}' is missing.");
                    continue;
                }
                try
                {
                    drills.Add(DrillSerializer.FromJson(asset.text));
                }
                catch (DrillFormatException e)
                {
                    Debug.LogError($"Official drill '{path}' is invalid: {e.Message}");
                }
            }
            return drills;
        }
    }
}
