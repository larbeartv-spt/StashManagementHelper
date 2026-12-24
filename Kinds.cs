using System;
using System.Collections.Generic;
using System.Linq;
using EFT.InventoryLogic;

namespace StashManagementHelper;

/// <summary>The kinds of item a case can be set to take. Every item in the game's handbook except containers has exactly one.</summary>
internal static class Kinds
{
    /// <summary>Name, words for the menu, and the item groups (or single items) of the game's database that belong to it.</summary>
    internal static readonly (string Id, string Label, string[] Nodes)[] All =
    [
        ("guns", "Guns", ["5422acb9af1c889c16000029"]),
        ("melee", "Knives and melee", ["5447e1d04bdc2dff2f8b4567"]),
        ("gunmods", "Gun parts and scopes", ["5448fe124bdc2da5018b4567"]),
        ("mags", "Magazines", ["5448bc234bdc2d3c308b4569", "610720f290b75a49ff2e5e25", "627a137bf21bc425b06ab944"]),
        ("ammo", "Ammo", ["5485a8684bdc2da71d8b4567", "543be5cb4bdc2deb348b4568"]),
        ("grenades", "Grenades", ["543be6564bdc2df4348b4568"]),
        ("armor", "Body armor and plate carriers", ["5448e54d4bdc2dcc718b4568", "6ae864769f8be12373086334"]),
        ("plates", "Armor plates", ["644120aa86ffbe10ee032b6f"]),
        ("helmets", "Helmets", ["6ae86466726040b858086332"]),
        ("helmetmods", "Helmet parts and night vision", ["6ae87504d7d0b1a8d6032d4b", "5a2c3a9486f774688b05e574", "5d21f59b6dbe99052b54ef83", "5c11046cd174af02a012e42b", "5a16b93dfcdbcbcae6687261", "5a16b8a9fcdbcb00165aa6ca", "689b8883b49f27df1c0873f8", "5c0695860db834001b735461", "5a398b75c4a282000a51a266", "68d159d46c606e46b605094d", "5a398ab9c4a282000c5a9842", "69ce4e3430056e9ce1007c78", "689dbded6c7e684817080c29"]),
        ("rigs", "Chest rigs", ["6ae864717886424b15086333", "5448e5284bdc2dcb718b4567"]),
        ("backpacks", "Backpacks", ["5448e53e4bdc2d60728b4567"]),
        ("headsets", "Headsets", ["5645bcb74bdc2ded0b8b4578"]),
        ("clothes", "Hats, masks and glasses", ["5a341c4086f77401f2541505", "5a341c4686f77469e155819e", "5448e5724bdc2ddf718b4568", "5b3f15d486f77432d0509248"]),
        ("meds", "Medicine and medical supplies", ["543be5664bdc2dd4348b4569", "57864c8c245977548867e7f1"]),
        ("food", "Food and drink", ["543be6674bdc2df1348b4569"]),
        ("loot", "Barter items and junk", ["5448eb774bdc2d0a728b4567"]),
        ("dogtags", "Dogtags", ["6aa0113024680d57d406b661"]),
        ("docs", "Documents, maps and posters", ["5448ecbe4bdc2d60728b4568", "567849dd4bdc2d150f8b456e", "6759673c76e93d8eb20b2080", "6aa06bf4e9b836a3a30e7616", "6a28212a0368f4438b0d0a45", "67a27459e3515dec4105927b", "6516b0f21e733a595c1016fb", "664b81bfa322b5b99a037a03"]),
        ("keys", "Keys and keycards", ["543be5e94bdc2df1348b4568"]),
        ("special", "Special gear and repair kits", ["5447e0e74bdc2d3c308b4567", "6a96adbd3d3dd4f0d102a724"]),
        ("money", "Money", ["543be5dd4bdc2deb348b4569"]),
    ];

    /// <summary>What each case can hold at all, for the menu. A case that isn't here can hold everything.</summary>
    private static readonly Dictionary<string, string[]> Accepts = new()
    {
        ["6a997c6e21aaf68dc6045d88"] = ["guns", "gunmods", "mags", "ammo", "helmetmods"],  // Weapon case
        ["62a09d3bcf4a99369e262447"] = ["keys"],  // Gingy keychain
        ["5c127c4486f7745625356c13"] = ["mags"],  // Magazine case
        ["67600929bd0a0549d70993f6"] = ["plates"],  // Ballistic plate case
        ["688b2dba67bf6fa26c07e918"] = ["loot"],  // Toolbox (Discord Version)
        ["60b0f6c058e0b0481a09ad11"] = ["money"],  // WZ Wallet
        ["590c60fc86f77412b13fddcf"] = ["docs", "keys", "money"],  // Document case
        ["6a99780174a5ba1141063ea7"] = ["docs", "keys", "money"],  // Documents case
        ["6937ecc3dbdccab44605fcf0"] = ["dogtags"],  // Twitch rare dogtag case
        ["67d3ed3271c17ff82e0a5b0b"] = ["keys"],  // Key case
        ["59fb016586f7746d0d4b423a"] = ["money"],  // Money case
        ["6937ecd37713b904480013ac"] = ["food"],  // Hot Rod beverage cooler bag
        ["619cbf7d23893217ec30b689"] = ["meds"],  // Injector case
        ["619cbf9e0a7c3a1a2731940a"] = ["money"],  // Keycard holder case
        ["6937eccbfd921faceb0dfecd"] = ["money"],  // Loui Peeton deluxe wallet
        ["5b6d9ce188a4501afc1b2b25"] = ["guns", "gunmods", "mags", "ammo", "helmetmods"],  // T H I C C Weapon case
        ["6a997c025aec2a3abc08b152"] = ["meds"],  // Medicine case
        ["59fafd4b86f7745ca07e1232"] = ["keys"],  // Key tool
        ["69f9d319c906cd16da03b374"] = ["money"],  // SheefGG piggy bank
        ["5d235bb686f77443f4331278"] = ["dogtags", "docs", "keys", "money"],  // S I C C organizational pouch
        ["697883474afb9f7de10380ba"] = ["docs"],  // Poster tube
        ["59fb023c86f7746d0d4b423c"] = ["guns", "gunmods", "mags", "ammo", "helmetmods"],  // Weapon case
        ["5aafbcd986f7745e590fff23"] = ["meds"],  // Medicine case
        ["5c093e3486f77430cb02e593"] = ["dogtags"],  // Dogtag case
        ["5c093db286f7740a1b2617e3"] = ["food"],  // Mr. Holodilnick thermal bag
        ["5e2af55f86f7746d4159f07c"] = ["grenades"],  // Grenade case
        ["5b7c710788a4506dec015957"] = ["meds", "loot", "dogtags", "docs", "special"],  // Lucky Scav Junk box
        ["567143bf4bdc2d1a0f8b4567"] = ["guns", "mags", "ammo"],  // Pistol case
        ["5783c43d2459774bbe137486"] = ["money"],  // Simple wallet
        ["5aafbde786f774389d0cbc0f"] = ["ammo"],  // Ammunition case
    };

    private static readonly Dictionary<string, string> ByNode = All.SelectMany(k => k.Nodes.Select(n => (n, k.Id))).ToDictionary(p => p.n, p => p.Id);
    private static readonly Dictionary<string, string> Known = new();  // item id -> kind

    /// <summary>The kind of an item, from the closest group it belongs to; null if it has none.</summary>
    internal static string Of(Item item)
    {
        var id = item.StringTemplateId;
        if (Known.TryGetValue(id, out var kind)) return kind;
        if (!ByNode.TryGetValue(id, out kind))
            for (var t = item.Template?.Parent; t != null; t = t.Parent)
                if (ByNode.TryGetValue(t._id.ToString(), out kind)) break;
        return Known[id] = kind;
    }

    internal static IEnumerable<(string Id, string Label)> For(string caseId)
        => All.Where(k => !Accepts.TryGetValue(caseId, out var some) || some.Contains(k.Id)).Select(k => (k.Id, k.Label));
}
