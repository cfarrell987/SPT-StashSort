using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using StashSort.Core;
using UnityEngine;

namespace StashSort.Ui
{
    /// <summary>
    /// Configuration Manager drawer for "Category order": a numbered list with Up / Down buttons
    /// instead of one long comma-separated text box. Collapsed it shows a short summary.
    /// </summary>
    internal static class CategoryOrderDrawer
    {
        private static bool _expanded;

        public static void Draw(ConfigEntryBase entry)
        {
            try
            {
                List<string> unknown;
                var order = CategoryOrder.Parse(entry.BoxedValue as string, out unknown);

                GUILayout.BeginVertical();
                GUILayout.BeginHorizontal();
                GUILayout.Label(Summary(order), GUILayout.ExpandWidth(true));
                if (GUILayout.Button(_expanded ? "Done" : "Edit", GUILayout.Width(50)))
                    _expanded = !_expanded;
                GUILayout.EndHorizontal();

                if (_expanded)
                {
                    for (int i = 0; i < order.Count; i++)
                    {
                        GUILayout.BeginHorizontal();
                        GUILayout.Label((i + 1) + ". " + order[i], GUILayout.ExpandWidth(true));
                        GUI.enabled = i > 0;
                        if (GUILayout.Button("Up", GUILayout.Width(44)))
                            entry.BoxedValue = CategoryOrder.Format(CategoryOrder.Move(order, i, -1));
                        GUI.enabled = i < order.Count - 1;
                        if (GUILayout.Button("Down", GUILayout.Width(52)))
                            entry.BoxedValue = CategoryOrder.Format(CategoryOrder.Move(order, i, +1));
                        GUI.enabled = true;
                        GUILayout.EndHorizontal();
                    }
                }
                GUILayout.EndVertical();
            }
            catch (Exception e)
            {
                GUI.enabled = true;
                Plugin.LogSource.LogError($"Category order editor failed: {e.Message}");
            }
        }

        private static string Summary(IReadOnlyList<Category> order)
        {
            int shown = Math.Min(3, order.Count);
            var parts = new string[shown];
            for (int i = 0; i < shown; i++)
                parts[i] = order[i].ToString();
            return string.Join(", ", parts) + (order.Count > shown ? ", …" : "");
        }
    }
}
