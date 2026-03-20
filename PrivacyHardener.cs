using System;
using System.Collections.Generic;
using Microsoft.Win32;

namespace DSTCO
{
    public class PrivacyTweak
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        public string RegistryPath { get; set; } = "";
        public string ValueName { get; set; } = "";
        public object HardenedValue { get; set; } = 0;
        public object DefaultValue { get; set; } = 1;
        public bool IsHardened { get; set; }
        public string Category { get; set; } = ""; // CAMERA, MIC, LOCATION, ADS, HISTORY, SYNC
    }

    public static class PrivacyHardener
    {
        public static List<PrivacyTweak> GetAllTweaks()
        {
            return new List<PrivacyTweak>
            {
                // === ADS ===
                new() { Id = "ad_id", Name = "Advertising ID", Description = "Disable advertising ID for app tracking",
                    RegistryPath = @"HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\AdvertisingInfo",
                    ValueName = "Enabled", HardenedValue = 0, DefaultValue = 1, Category = "ADS" },

                new() { Id = "ad_info", Name = "Ad Info", Description = "Disable apps using advertising ID",
                    RegistryPath = @"HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Privacy",
                    ValueName = "TailoredExperiencesWithDiagnosticDataEnabled", HardenedValue = 0, DefaultValue = 1, Category = "ADS" },

                // === LOCATION ===
                new() { Id = "location", Name = "Location Service", Description = "Disable system-wide location tracking",
                    RegistryPath = @"HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\location",
                    ValueName = "Value", HardenedValue = "Deny", DefaultValue = "Allow", Category = "LOCATION" },

                // === CAMERA ===
                new() { Id = "camera", Name = "Camera Access", Description = "Disable background app camera access",
                    RegistryPath = @"HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\webcam",
                    ValueName = "Value", HardenedValue = "Deny", DefaultValue = "Allow", Category = "CAMERA" },

                // === MICROPHONE ===
                new() { Id = "mic", Name = "Microphone Access", Description = "Disable background app microphone access",
                    RegistryPath = @"HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone",
                    ValueName = "Value", HardenedValue = "Deny", DefaultValue = "Allow", Category = "MIC" },

                // === HISTORY ===
                new() { Id = "activity_history", Name = "Activity History", Description = "Disable activity history collection",
                    RegistryPath = @"HKLM:\SOFTWARE\Policies\Microsoft\Windows\System",
                    ValueName = "EnableActivityFeed", HardenedValue = 0, DefaultValue = 1, Category = "HISTORY" },

                new() { Id = "publish_activity", Name = "Publish Activity", Description = "Disable publishing user activities to Microsoft",
                    RegistryPath = @"HKLM:\SOFTWARE\Policies\Microsoft\Windows\System",
                    ValueName = "PublishUserActivities", HardenedValue = 0, DefaultValue = 1, Category = "HISTORY" },

                new() { Id = "upload_activity", Name = "Upload Activity", Description = "Disable uploading user activities",
                    RegistryPath = @"HKLM:\SOFTWARE\Policies\Microsoft\Windows\System",
                    ValueName = "UploadUserActivities", HardenedValue = 0, DefaultValue = 1, Category = "HISTORY" },

                // === SEARCH ===
                new() { Id = "web_search", Name = "Web Search in Start", Description = "Disable web search results in Start menu",
                    RegistryPath = @"HKCU:\SOFTWARE\Policies\Microsoft\Windows\Explorer",
                    ValueName = "DisableSearchBoxSuggestions", HardenedValue = 1, DefaultValue = 0, Category = "SEARCH" },

                new() { Id = "bing_search", Name = "Bing Search", Description = "Disable Bing search in Windows Search",
                    RegistryPath = @"HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Search",
                    ValueName = "BingSearchEnabled", HardenedValue = 0, DefaultValue = 1, Category = "SEARCH" },

                new() { Id = "search_highlights", Name = "Search Highlights", Description = "Disable search highlights (news/trending)",
                    RegistryPath = @"HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\SearchSettings",
                    ValueName = "IsDynamicSearchBoxEnabled", HardenedValue = 0, DefaultValue = 1, Category = "SEARCH" },

                // === SYNC ===
                new() { Id = "settings_sync", Name = "Settings Sync", Description = "Disable syncing Windows settings to cloud",
                    RegistryPath = @"HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\SettingSync",
                    ValueName = "SyncPolicy", HardenedValue = 5, DefaultValue = 1, Category = "SYNC" },

                new() { Id = "clipboard_sync", Name = "Clipboard Sync", Description = "Disable cloud clipboard sync",
                    RegistryPath = @"HKCU:\SOFTWARE\Microsoft\Clipboard",
                    ValueName = "EnableClipboardHistory", HardenedValue = 0, DefaultValue = 1, Category = "SYNC" },

                // === SPEECH ===
                new() { Id = "speech_data", Name = "Speech Data", Description = "Disable sending speech data to Microsoft",
                    RegistryPath = @"HKCU:\SOFTWARE\Microsoft\Speech_OneCore\Settings\OnlineSpeechPrivacy",
                    ValueName = "HasAccepted", HardenedValue = 0, DefaultValue = 1, Category = "SPEECH" },

                // === HANDWRITING ===
                new() { Id = "handwriting", Name = "Handwriting Data", Description = "Disable sending handwriting data",
                    RegistryPath = @"HKCU:\SOFTWARE\Microsoft\InputPersonalization",
                    ValueName = "RestrictImplicitInkCollection", HardenedValue = 1, DefaultValue = 0, Category = "INPUT" },

                new() { Id = "typing_data", Name = "Typing Data", Description = "Disable sending typing data to Microsoft",
                    RegistryPath = @"HKCU:\SOFTWARE\Microsoft\InputPersonalization",
                    ValueName = "RestrictImplicitTextCollection", HardenedValue = 1, DefaultValue = 0, Category = "INPUT" },

                // === LOCKSCREEN ===
                new() { Id = "lockscreen_tips", Name = "Lock Screen Tips", Description = "Disable tips and tricks on lock screen",
                    RegistryPath = @"HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\ContentDeliveryManager",
                    ValueName = "RotatingLockScreenOverlayEnabled", HardenedValue = 0, DefaultValue = 1, Category = "ADS" },

                new() { Id = "lockscreen_facts", Name = "Lock Screen Facts", Description = "Disable fun facts on lock screen",
                    RegistryPath = @"HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\ContentDeliveryManager",
                    ValueName = "SubscribedContent-338387Enabled", HardenedValue = 0, DefaultValue = 1, Category = "ADS" },

                // === WIFI SENSE ===
                new() { Id = "wifi_sense", Name = "WiFi Sense", Description = "Disable automatic connection to suggested hotspots",
                    RegistryPath = @"HKLM:\SOFTWARE\Microsoft\WcmSvc\wifinetworkmanager\config",
                    ValueName = "AutoConnectAllowedOEM", HardenedValue = 0, DefaultValue = 1, Category = "NETWORK" },
            };
        }

        public static List<PrivacyTweak> ScanAll()
        {
            var tweaks = GetAllTweaks();

            foreach (var tweak in tweaks)
            {
                try
                {
                    var cleanPath = tweak.RegistryPath.Replace("HKLM:\\", "").Replace("HKCU:\\", "");
                    var root = tweak.RegistryPath.StartsWith("HKLM") ? Registry.LocalMachine : Registry.CurrentUser;

                    using var key = root.OpenSubKey(cleanPath);
                    var currentVal = key?.GetValue(tweak.ValueName);

                    if (currentVal == null)
                    {
                        tweak.IsHardened = false; // Not set = using default (usually permissive)
                    }
                    else
                    {
                        tweak.IsHardened = currentVal.ToString() == tweak.HardenedValue.ToString();
                    }
                }
                catch
                {
                    tweak.IsHardened = false;
                }
            }

            return tweaks;
        }

        public static (int applied, int failed) HardenAll()
        {
            var tweaks = GetAllTweaks();
            int applied = 0, failed = 0;

            foreach (var tweak in tweaks)
            {
                if (ApplyTweak(tweak)) applied++; else failed++;
            }

            return (applied, failed);
        }

        public static bool ApplyTweak(PrivacyTweak tweak)
        {
            try
            {
                var cleanPath = tweak.RegistryPath.Replace("HKLM:\\", "").Replace("HKCU:\\", "");
                var root = tweak.RegistryPath.StartsWith("HKLM") ? Registry.LocalMachine : Registry.CurrentUser;

                using var key = root.CreateSubKey(cleanPath);
                if (tweak.HardenedValue is string strVal)
                    key.SetValue(tweak.ValueName, strVal, RegistryValueKind.String);
                else
                    key.SetValue(tweak.ValueName, tweak.HardenedValue, RegistryValueKind.DWord);

                return true;
            }
            catch { return false; }
        }

        public static bool RevertTweak(PrivacyTweak tweak)
        {
            try
            {
                var cleanPath = tweak.RegistryPath.Replace("HKLM:\\", "").Replace("HKCU:\\", "");
                var root = tweak.RegistryPath.StartsWith("HKLM") ? Registry.LocalMachine : Registry.CurrentUser;

                using var key = root.CreateSubKey(cleanPath);
                if (tweak.DefaultValue is string strVal)
                    key.SetValue(tweak.ValueName, strVal, RegistryValueKind.String);
                else
                    key.SetValue(tweak.ValueName, tweak.DefaultValue, RegistryValueKind.DWord);

                return true;
            }
            catch { return false; }
        }
    }
}
