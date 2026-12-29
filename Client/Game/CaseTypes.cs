using System.Collections.Generic;
using System.Linq;
using StashSort.Core;

namespace StashSort.Game
{
    /// <summary>
    /// Named case types and their template ids, used for the per-case routing toggles.
    /// Ids verified against SPT 5.0 (client 1.3.5) items.json / en.json. Names absent from this game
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
                ("Money case", "59fb016586f7746d0d4b423a", true),
                ("Lucky Scav Junk box", "5b7c710788a4506dec015957", true),
                ("Ballistic plate case", "67600929bd0a0549d70993f6", true),
                ("Dogtag case", "5c093e3486f77430cb02e593", true),
                ("Mr. Holodilnick thermal bag", "5c093db286f7740a1b2617e3", true),
                ("Pistol case", "567143bf4bdc2d1a0f8b4567", true),
                ("Key case", "67d3ed3271c17ff82e0a5b0b", true),
                ("Gingy keychain", "62a09d3bcf4a99369e262447", true),
                ("Toolbox (Discord Version)", "688b2dba67bf6fa26c07e918", true),
                // English names in en.json are spelled "T H I C C ...".
                ("THICC Item case", "5c0a840b86f7742ffa4f2482", false),
                ("THICC Weapon case", "5b6d9ce188a4501afc1b2b25", false),
                ("Item case", "59fb042886f7746c5005a7b2", false),
                // Vanilla "Weapon case" (en.json); the brief's "Weapons case".
                ("Weapons case", "59fb023c86f7746d0d4b423c", false),
                ("S I C C organizational pouch", "5d235bb686f77443f4331278", false),
                ("Simple wallet", "5783c43d2459774bbe137486", true),
                ("WZ Wallet", "60b0f6c058e0b0481a09ad11", true),
                ("Streamer item case", "66bc98a01a47be227a5e956e", false),
            };

        // Documents case is left out on purpose: players keep raid keys in it by hand.
        /// <summary>Containers never routed into, not even by "Route into other containers".</summary>
        public static readonly ISet<string> Excluded = new HashSet<string> { "590c60fc86f77412b13fddcf" }; // Documents case

        /// <summary>Cases tried before any other that accepts the item (the big Key case before the Key tool).</summary>
        public static readonly ISet<string> Preferred = new HashSet<string> { "Key case" };

        // Wallets also accept keycards; only money is routed into them (keycards go to the holder case).
        private static readonly Dictionary<string, Category> _onlyCategory = new Dictionary<string, Category>
        {
            { "Simple wallet", Category.Money },
            { "WZ Wallet", Category.Money },
        };

        /// <summary>The one category a case type may be routed, or null for anything its filters take.</summary>
        public static Category? OnlyCategory(string caseType)
        {
            Category c;
            return caseType != null && _onlyCategory.TryGetValue(caseType, out c) ? c : (Category?)null;
        }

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
