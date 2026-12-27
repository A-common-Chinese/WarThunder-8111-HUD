// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

namespace WtHud.Engine;

/// <summary>
/// Loads the legacy custom unit file and any enabled custom feature packages, keeping every
/// path inside the data directory and rejecting invalid documents.
/// </summary>
public static class HudCustomFeatureLoader
{
    public static List<HudUnitDocument> Load(HudFeatureFile features, string dataDirectory,
                                             out List<string> errors)
    {
        var errorList = new List<string>();
        errors = errorList;
        var documents = new List<HudUnitDocument>();
        var root = Path.GetFullPath(dataDirectory);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var variables = HudVariableStore.Load(dataDirectory).ToVariables().Keys.ToList();

        void LoadOne(string? relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath)) return;
            string full;
            try
            {
                full = Path.GetFullPath(Path.Combine(root, relativePath));
            }
            catch (Exception ex)
            {
                errorList.Add("invalid feature path: " + relativePath + " (" + ex.Message + ")");
                return;
            }
            if (!full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(full, root, StringComparison.OrdinalIgnoreCase))
            {
                errorList.Add("feature path escapes the data directory: " + relativePath);
                return;
            }
            if (!seen.Add(full))
                return;
            var document = HudUnitDocument.Load(full);
            if (document is null)
            {
                errorList.Add("feature document not found or invalid: " + relativePath);
                return;
            }
            var validation = document.Validate(variables);
            if (validation.Count > 0)
            {
                errorList.Add(relativePath + ": " + string.Join("; ", validation));
                return;
            }
            documents.Add(document);
        }

        if (features.IsEnabled("custom"))
            LoadOne(features.CustomUnitFile);
        foreach (var feature in features.CustomFeatures)
        {
            if (!feature.Enabled) continue;
            if (string.IsNullOrWhiteSpace(feature.Id))
                errorList.Add("custom feature id is empty: " + feature.File);
            LoadOne(feature.File);
        }
        return documents;
    }

    public static IReadOnlyList<HudUnit> Units(IEnumerable<HudUnitDocument> documents) =>
        documents.SelectMany(d => d.ToUnits()).ToList();

}
