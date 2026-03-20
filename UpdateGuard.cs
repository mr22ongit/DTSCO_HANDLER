using System;
using System.Collections.Generic;
using System.Linq;

namespace DSTCO
{
    public class DriftItem
    {
        public string ItemId { get; set; } = "";
        public string Name { get; set; } = "";
        public string Type { get; set; } = "";
        public string ExpectedState { get; set; } = "disabled";
        public string ActualState { get; set; } = "";
    }

    // Detects when Windows Update or other processes revert our changes
    public static class UpdateGuard
    {
        public static List<DriftItem> DetectDrift(List<ScannedItem> scannedItems)
        {
            var drifted = new List<DriftItem>();
            var policy = Enforcer.LoadPolicy();

            if (policy.Rules.Count == 0) return drifted;

            foreach (var rule in policy.Rules)
            {
                // Find the matching scanned item
                var scanned = scannedItems.FirstOrDefault(s => s.Id == rule.ItemId);
                if (scanned == null) continue;

                bool hasDrifted = false;
                string actualState = scanned.Status.ToString();

                switch (rule.Type)
                {
                    case "service":
                        // Should be disabled/stopped, but it's running or enabled
                        hasDrifted = scanned.Status == ItemStatus.Running ||
                                     (scanned.Status != ItemStatus.Disabled && scanned.Status != ItemStatus.NotFound);
                        break;

                    case "task":
                        // Should be disabled, but it's enabled/ready
                        hasDrifted = scanned.Status == ItemStatus.Enabled;
                        break;

                    case "registry":
                        // Should match disable value, but it doesn't
                        hasDrifted = scanned.Status == ItemStatus.Enabled;
                        break;

                    case "firewall":
                        // Should be blocked, but it's allowed
                        hasDrifted = scanned.Status == ItemStatus.Enabled;
                        break;
                }

                if (hasDrifted)
                {
                    drifted.Add(new DriftItem
                    {
                        ItemId = rule.ItemId,
                        Name = rule.Name,
                        Type = rule.Type,
                        ExpectedState = "disabled",
                        ActualState = actualState
                    });
                }
            }

            return drifted;
        }
    }
}
