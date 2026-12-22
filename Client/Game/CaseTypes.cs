using System.Collections.Generic;
using System.Linq;

namespace StashSort.Game
{
    /// <summary>
    /// Named case types and their template ids, used for the per-case routing toggles.
    /// Ids verified against SPT 4.1 items.json / en.json. Names absent from this game
    /// version ("Scav junk box", "Weapons case" as a distinct item) are omitted.
    /// </summary>
    internal static class CaseTypes
    {
        public static readonly IReadOnlyList<(string Name, string TemplateId, bool DefaultOn)> All =
            new List<(string, string, bool)>
            {
                ("Medicine case", "5aafbcd986f7745e590fff23", true),
                ("Ammunition case", "5aafbde786f774389d0cbc0f", true),
                ("Grenade case", "5e2af55f86f7746d4159f07c", true),
                ("Magazine case", "5c127c4486f7745625356c13", true),
                ("Injector case", "619cbf7d23893217ec30b689", true),
                ("Key tool", "59fafd4b86f7745ca07e1232", true),
                ("Keycard holder case", "619cbf9e0a7c3a1a2731940a", true),
                ("Documents case", "590c60fc86f77412b13fddcf", true),
                ("Money case", "59fb016586f7746d0d4b423a", true),
                ("Lucky Scav Junk box", "5b7c710788a4506dec015957", true),
                ("Ballistic plate case", "67600929bd0a0549d70993f6", true),
                // English names in en.json are spelled "T H I C C ...".
                ("THICC Item case", "5c0a840b86f7742ffa4f2482", false),
                ("THICC Weapon case", "5b6d9ce188a4501afc1b2b25", false),
                ("Item case", "59fb042886f7746c5005a7b2", false),
                // Vanilla "Weapon case" (en.json); the brief's "Weapons case".
                ("Weapons case", "59fb023c86f7746d0d4b423c", false),
                ("S I C C organizational pouch", "5d235bb686f77443f4331278", false),
            };

        private static readonly Dictionary<string, string> _byId =
            All.ToDictionary(c => c.TemplateId, c => c.Name);

        /// <summary>Case type name for a template id, or null if it is not a known case.</summary>
        public static string TypeOf(string templateId)
        {
            string name;
            return templateId != null && _byId.TryGetValue(templateId, out name) ? name : null;
        }
    }
}
