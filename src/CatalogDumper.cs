using System;
using System.Collections.Generic;
using System.IO;
using Bundles;
using HarmonyLib;
using Munitions;
using Ships;
using SmallCraft;
using UnityEngine;
using Utility;
using Utility.Localization;
using System.Globalization;
using System.Text;

namespace PersistentCampaign
{
    public static class CatalogDumper
    {
        public static void DumpCatalog()
        {
            try
            {
                BundleManager bm = BundleManager.Instance;
                if (bm == null) return;

                var catalog = new WarRoomCatalog
                {
                    schemaVersion = 1,
                    generatedUtc = DateTime.UtcNow.ToString("o")
                };

                // 1. Hulls
                var seenHulls = new HashSet<string>();
                foreach (BaseHull hull in bm.AllHulls)
                {
                    if (hull == null || string.IsNullOrEmpty(hull.SaveKey)) continue;
                    if (!seenHulls.Add(hull.SaveKey)) continue;

                    float structureHp = 0f;
                    if (hull.Structure != null)
                    {
                        structureHp = Traverse.Create(hull.Structure).Field("_baseIntegrity").GetValue<float>();
                    }

                    var dto = new HullEntry
                    {
                        saveKey = hull.SaveKey,
                        className = hull.ClassName ?? hull.name,
                        classification = LocalizeSafe(hull.HullClassification),
                        sizeClass = hull.SizeClass.ToString(),
                        factionKey = hull.FactionKey ?? "",
                        pointCost = hull.PointCost,
                        baseCrew = hull.BaseCrewComplement,
                        structureHP = structureHp,
                        isModular = hull is RandomModularHull
                    };

                    // Guard against RandomModularHull prefabs whose _allPieces isn't populated yet
                    try
                    {
                        var subParts = hull.AllSubParts;
                        if (subParts != null)
                        {
                            foreach (HullPart part in subParts)
                            {
                                if (part == null || part is HullComponent) continue;
                                var t = Traverse.Create(part);
                                dto.internalParts.Add(new InternalPartEntry
                                {
                                    partKey = part.PartKey ?? "",
                                    name = LocalizeSafe(part.UIName),
                                    maxHP = t.Field("_maxHealth").GetValue<float>(),
                                    functioningThreshold = t.Field("_functioningThreshold").GetValue<float>(),
                                    damageThreshold = t.Field("_damageThreshold").GetValue<float>(),
                                    reinforced = part.IsReinforced
                                });
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"CATALOG :: Skipped internal parts for {hull.SaveKey}: {ex.Message}");
                    }

                    catalog.hulls.Add(dto);
                }

                // 2. Components
                var seenComponents = new HashSet<string>();
                foreach (HullComponent comp in bm.AllComponents)
                {
                    if (comp == null || string.IsNullOrEmpty(comp.SaveKey)) continue;
                    if (!seenComponents.Add(comp.SaveKey)) continue;

                    var t = Traverse.Create(comp);
                    var dto = new ComponentEntry
                    {
                        saveKey = comp.SaveKey,
                        name = LocalizeSafe(comp.ComponentName),
                        category = comp.Category ?? "",
                        socketType = comp.Type.ToString(),
                        pointCost = comp.PointCost,
                        compoundingCost = comp.CompoundingCost,
                        firstInstanceFree = comp.FirstInstanceFree,
                        canTile = comp.CanTile,
                        sizeX = comp.Size.x,
                        sizeY = comp.Size.y,
                        sizeZ = comp.Size.z,
                        maxHP = t.Field("_maxHealth").GetValue<float>(),
                        functioningThreshold = t.Field("_functioningThreshold").GetValue<float>(),
                        damageThreshold = t.Field("_damageThreshold").GetValue<float>(),
                        reinforced = comp.IsReinforced
                    };

                    if (comp is DCLockerComponent locker)
                    {
                        dto.isDCLocker = true;
                        dto.dcTeams = locker.TeamsProduced;
                        dto.dcCanRestore = locker.TeamsCanRestore;
                        dto.dcRestoreCapacity = Traverse.Create(locker).Field("_restoreCount").GetValue<int>();
                    }

                    catalog.components.Add(dto);
                }

                // 3. Munitions
                var seenMunitions = new HashSet<string>();
                foreach (IMunition mun in bm.AllMunitions)
                {
                    if (mun == null || string.IsNullOrEmpty(mun.SaveKey)) continue;
                    if (!seenMunitions.Add(mun.SaveKey)) continue;

                    catalog.munitions.Add(new MunitionEntry
                    {
                        saveKey = mun.SaveKey,
                        name = LocalizeSafe(string.IsNullOrEmpty(mun.MunitionDisplayName) ? mun.MunitionName : mun.MunitionDisplayName),
                        factionKey = mun.FactionKey ?? "",
                        type = mun.Type.ToString(),
                        role = mun.Role.ToString(),
                        tagClass = mun.Tags.Class ?? "",
                        tagSubclass = mun.Tags.Subclass ?? "",
                        pointCost = mun.PointCost,
                        pointDivision = mun.PointDivision
                    });
                }

                // 4. Spaceframes (Strike Craft)
                var seenFrames = new HashSet<string>();
                foreach (Spacecraft craft in bm.AllSpaceframes)
                {
                    if (craft == null || string.IsNullOrEmpty(craft.FrameKey)) continue;
                    if (!seenFrames.Add(craft.FrameKey)) continue;

                    catalog.spaceframes.Add(new SpaceframeEntry
                    {
                        frameKey = craft.FrameKey,
                        frameName = craft.FrameName ?? craft.name,
                        designationBase = craft.DesignationBase ?? "",
                        frameClass = LocalizeSafe(craft.FrameClass),
                        factionKey = craft.FactionKey ?? "",
                        basePointCost = craft.BasePointCost,
                        maxHP = craft.MaxHealth,
                        storageUnits = craft.StorageUnits
                    });
                }

                FilePath outPath = new FilePath("WarRoomCatalog.json", "Saves");
                string dir = Path.GetDirectoryName(outPath.RelativePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                File.WriteAllText(outPath.RelativePath, SerializeCatalog(catalog), Encoding.UTF8);

                Debug.Log($"CATALOG :: Exported {catalog.hulls.Count} hulls, {catalog.components.Count} components, " +
                          $"{catalog.munitions.Count} munitions, {catalog.spaceframes.Count} spaceframes -> {outPath.RelativePath}");
            }
            catch (Exception e)
            {
                Debug.LogError("CATALOG :: Dump failed: " + e);
            }
        }

        private static string LocalizeSafe(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            try
            {
                return raw.Localize(Array.Empty<ValueTuple<string, object>>());
            }
            catch
            {
                // Fallback: unwrap "$TOKEN|Fallback|" if localization throws
                int firstPipe = raw.IndexOf('|');
                int lastPipe = raw.LastIndexOf('|');
                if (raw.StartsWith("$") && firstPipe > 0 && lastPipe > firstPipe)
                {
                    return raw.Substring(firstPipe + 1, lastPipe - firstPipe - 1);
                }
                return raw;
            }
        }

        private static string SerializeCatalog(WarRoomCatalog c)
        {
            var sb = new StringBuilder(65536);
            sb.AppendLine("{");
            sb.Append("  \"schemaVersion\": ").Append(c.schemaVersion).AppendLine(",");
            sb.Append("  \"generatedUtc\": ").Append(Js(c.generatedUtc)).AppendLine(",");

            // Hulls
            sb.AppendLine("  \"hulls\": [");
            for (int i = 0; i < c.hulls.Count; i++)
            {
                var h = c.hulls[i];
                sb.AppendLine("    {");
                sb.Append("      \"saveKey\": ").Append(Js(h.saveKey)).AppendLine(",");
                sb.Append("      \"className\": ").Append(Js(h.className)).AppendLine(",");
                sb.Append("      \"classification\": ").Append(Js(h.classification)).AppendLine(",");
                sb.Append("      \"sizeClass\": ").Append(Js(h.sizeClass)).AppendLine(",");
                sb.Append("      \"factionKey\": ").Append(Js(h.factionKey)).AppendLine(",");
                sb.Append("      \"pointCost\": ").Append(h.pointCost).AppendLine(",");
                sb.Append("      \"baseCrew\": ").Append(h.baseCrew).AppendLine(",");
                sb.Append("      \"structureHP\": ").Append(Jf(h.structureHP)).AppendLine(",");
                sb.Append("      \"isModular\": ").Append(Jb(h.isModular)).AppendLine(",");
                sb.AppendLine("      \"internalParts\": [");
                for (int j = 0; j < h.internalParts.Count; j++)
                {
                    var p = h.internalParts[j];
                    sb.Append("        { \"partKey\": ").Append(Js(p.partKey))
                      .Append(", \"name\": ").Append(Js(p.name))
                      .Append(", \"maxHP\": ").Append(Jf(p.maxHP))
                      .Append(", \"functioningThreshold\": ").Append(Jf(p.functioningThreshold))
                      .Append(", \"damageThreshold\": ").Append(Jf(p.damageThreshold))
                      .Append(", \"reinforced\": ").Append(Jb(p.reinforced))
                      .Append(j < h.internalParts.Count - 1 ? " }," : " }").AppendLine();
                }
                sb.AppendLine("      ]");
                sb.AppendLine(i < c.hulls.Count - 1 ? "    }," : "    }");
            }
            sb.AppendLine("  ],");

            // Components
            sb.AppendLine("  \"components\": [");
            for (int i = 0; i < c.components.Count; i++)
            {
                var x = c.components[i];
                sb.AppendLine("    {");
                sb.Append("      \"saveKey\": ").Append(Js(x.saveKey)).AppendLine(",");
                sb.Append("      \"name\": ").Append(Js(x.name)).AppendLine(",");
                sb.Append("      \"category\": ").Append(Js(x.category)).AppendLine(",");
                sb.Append("      \"socketType\": ").Append(Js(x.socketType)).AppendLine(",");
                sb.Append("      \"pointCost\": ").Append(x.pointCost).AppendLine(",");
                sb.Append("      \"compoundingCost\": ").Append(Jb(x.compoundingCost)).AppendLine(",");
                sb.Append("      \"firstInstanceFree\": ").Append(Jb(x.firstInstanceFree)).AppendLine(",");
                sb.Append("      \"canTile\": ").Append(Jb(x.canTile)).AppendLine(",");
                sb.Append("      \"sizeX\": ").Append(x.sizeX).AppendLine(",");
                sb.Append("      \"sizeY\": ").Append(x.sizeY).AppendLine(",");
                sb.Append("      \"sizeZ\": ").Append(x.sizeZ).AppendLine(",");
                sb.Append("      \"maxHP\": ").Append(Jf(x.maxHP)).AppendLine(",");
                sb.Append("      \"functioningThreshold\": ").Append(Jf(x.functioningThreshold)).AppendLine(",");
                sb.Append("      \"damageThreshold\": ").Append(Jf(x.damageThreshold)).AppendLine(",");
                sb.Append("      \"reinforced\": ").Append(Jb(x.reinforced)).AppendLine(",");
                sb.Append("      \"isDCLocker\": ").Append(Jb(x.isDCLocker)).AppendLine(",");
                sb.Append("      \"dcTeams\": ").Append(x.dcTeams).AppendLine(",");
                sb.Append("      \"dcCanRestore\": ").Append(Jb(x.dcCanRestore)).AppendLine(",");
                sb.Append("      \"dcRestoreCapacity\": ").Append(x.dcRestoreCapacity).AppendLine();
                sb.AppendLine(i < c.components.Count - 1 ? "    }," : "    }");
            }
            sb.AppendLine("  ],");

            // Munitions
            sb.AppendLine("  \"munitions\": [");
            for (int i = 0; i < c.munitions.Count; i++)
            {
                var m = c.munitions[i];
                sb.AppendLine("    {");
                sb.Append("      \"saveKey\": ").Append(Js(m.saveKey)).AppendLine(",");
                sb.Append("      \"name\": ").Append(Js(m.name)).AppendLine(",");
                sb.Append("      \"factionKey\": ").Append(Js(m.factionKey)).AppendLine(",");
                sb.Append("      \"type\": ").Append(Js(m.type)).AppendLine(",");
                sb.Append("      \"role\": ").Append(Js(m.role)).AppendLine(",");
                sb.Append("      \"tagClass\": ").Append(Js(m.tagClass)).AppendLine(",");
                sb.Append("      \"tagSubclass\": ").Append(Js(m.tagSubclass)).AppendLine(",");
                sb.Append("      \"pointCost\": ").Append(m.pointCost).AppendLine(",");
                sb.Append("      \"pointDivision\": ").Append(m.pointDivision).AppendLine();
                sb.AppendLine(i < c.munitions.Count - 1 ? "    }," : "    }");
            }
            sb.AppendLine("  ],");

            // Spaceframes
            sb.AppendLine("  \"spaceframes\": [");
            for (int i = 0; i < c.spaceframes.Count; i++)
            {
                var s = c.spaceframes[i];
                sb.AppendLine("    {");
                sb.Append("      \"frameKey\": ").Append(Js(s.frameKey)).AppendLine(",");
                sb.Append("      \"frameName\": ").Append(Js(s.frameName)).AppendLine(",");
                sb.Append("      \"designationBase\": ").Append(Js(s.designationBase)).AppendLine(",");
                sb.Append("      \"frameClass\": ").Append(Js(s.frameClass)).AppendLine(",");
                sb.Append("      \"factionKey\": ").Append(Js(s.factionKey)).AppendLine(",");
                sb.Append("      \"basePointCost\": ").Append(s.basePointCost).AppendLine(",");
                sb.Append("      \"maxHP\": ").Append(Jf(s.maxHP)).AppendLine(",");
                sb.Append("      \"storageUnits\": ").Append(s.storageUnits).AppendLine();
                sb.AppendLine(i < c.spaceframes.Count - 1 ? "    }," : "    }");
            }
            sb.AppendLine("  ]");
            sb.AppendLine("}");
            return sb.ToString();
        }

        private static string Jb(bool v) => v ? "true" : "false";

        private static string Jf(float v) =>
            (float.IsNaN(v) || float.IsInfinity(v)) ? "0" : v.ToString(CultureInfo.InvariantCulture);

        private static string Js(string s)
        {
            if (string.IsNullOrEmpty(s)) return "\"\"";
            var sb = new StringBuilder(s.Length + 2);
            sb.Append('"');
            foreach (char ch in s)
            {
                switch (ch)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (ch < 32) sb.AppendFormat("\\u{0:X4}", (int)ch);
                        else sb.Append(ch);
                        break;
                }
            }
            sb.Append('"');
            return sb.ToString();
        }

        [Serializable]
        public class WarRoomCatalog
        {
            public int schemaVersion;
            public string generatedUtc;
            public List<HullEntry> hulls = new List<HullEntry>();
            public List<ComponentEntry> components = new List<ComponentEntry>();
            public List<MunitionEntry> munitions = new List<MunitionEntry>();
            public List<SpaceframeEntry> spaceframes = new List<SpaceframeEntry>();
        }

        [Serializable]
        public class HullEntry
        {
            public string saveKey;
            public string className;
            public string classification;
            public string sizeClass;
            public string factionKey;
            public int pointCost;
            public int baseCrew;
            public float structureHP;
            public bool isModular;
            public List<InternalPartEntry> internalParts = new List<InternalPartEntry>();
        }

        [Serializable]
        public class InternalPartEntry
        {
            public string partKey;
            public string name;
            public float maxHP;
            public float functioningThreshold;
            public float damageThreshold;
            public bool reinforced;
        }

        [Serializable]
        public class ComponentEntry
        {
            public string saveKey;
            public string name;
            public string category;
            public string socketType;
            public int pointCost;
            public bool compoundingCost;
            public bool firstInstanceFree;
            public bool canTile;
            public int sizeX;
            public int sizeY;
            public int sizeZ;
            public float maxHP;
            public float functioningThreshold;
            public float damageThreshold;
            public bool reinforced;
            public bool isDCLocker;
            public int dcTeams;
            public bool dcCanRestore;
            public int dcRestoreCapacity;
        }

        [Serializable]
        public class MunitionEntry
        {
            public string saveKey;
            public string name;
            public string factionKey;
            public string type;
            public string role;
            public string tagClass;
            public string tagSubclass;
            public int pointCost;
            public int pointDivision;
        }

        [Serializable]
        public class SpaceframeEntry
        {
            public string frameKey;
            public string frameName;
            public string designationBase;
            public string frameClass;
            public string factionKey;
            public int basePointCost;
            public float maxHP;
            public int storageUnits;
        }
    }
}