using System;
using System.Collections.Generic;

namespace PennyPet
{
    // Platform-neutral settings state. Storage paths, backups and retry
    // notifications belong to the platform adapter, not this model.
    internal class PetSettingsData
    {
        public bool HasLocation;
        public int X;
        public int Y;
        // DRT-12 durable Pet placement. Raw X/Y remain compatibility-only.
        public string PetPreferredTargetKey = String.Empty;
        public int PetPreferredLocalLogicalX;
        public int PetPreferredLocalLogicalY;
        public bool StartupPreferenceInitialized;
        public bool StartAtLogin;
        public int ScalePercent = 100;
        public bool ShowKeyOverlay;
        public bool KeyboardPrivacyNoticeAccepted;
        public int KeyOverlayScalePercent = 100;
        public bool SilentMode;
        public string StickyBackupDirectory = String.Empty;
        public bool DailyContentEnabled = true;
        public bool SolarTermEnabled = true;
        public bool AlmanacEnabled = true;
        public bool WeatherEnabled;
        public string WeatherLocationName = String.Empty;
        public string WeatherLocationAdmin1 = String.Empty;
        public string WeatherLocationCountry = String.Empty;
        public double WeatherLatitude;
        public double WeatherLongitude;
        public string WeatherTimezone = String.Empty;
        public ZodiacSign ZodiacSign = ZodiacSign.None;
        public int UserBirthdayMonth;
        public int UserBirthdayDay;
        public string LastDailyBriefingDate = String.Empty;
        public string DailyLedgerDate = String.Empty;
        public int DailyLedgerDaypartsMask;
        public string DailyLedgerUsedMeaningfulIds = String.Empty;
        public readonly List<ReminderItem> Reminders =
            new List<ReminderItem>();

        public void SetReminders(IEnumerable<ReminderItem> items)
        {
            if (items == null)
            {
                Reminders.Clear();
                return;
            }
            List<ReminderItem> source = new List<ReminderItem>(items);
            Reminders.Clear();
            foreach (ReminderItem item in source)
            {
                if (item == null ||
                    Reminders.Count >= ReminderSchedule.MaximumItems) continue;
                Reminders.Add(new ReminderItem(item.DeadlineUtc, item.Text,
                    item.SourceNoteId, item.FontSizeTwips / 20F,
                    item.PreAlertEnabled));
            }
        }

        internal void CopyFrom(PetSettingsData source)
        {
            if (source == null || Object.ReferenceEquals(source, this)) return;
            HasLocation = source.HasLocation;
            X = source.X;
            Y = source.Y;
            PetPreferredTargetKey =
                source.PetPreferredTargetKey ?? String.Empty;

            PetPreferredLocalLogicalX =
                source.PetPreferredLocalLogicalX;

            PetPreferredLocalLogicalY =
                source.PetPreferredLocalLogicalY;
            StartupPreferenceInitialized = source.StartupPreferenceInitialized;
            StartAtLogin = source.StartAtLogin;
            ScalePercent = source.ScalePercent;
            ShowKeyOverlay = source.ShowKeyOverlay;
            KeyboardPrivacyNoticeAccepted =
                source.KeyboardPrivacyNoticeAccepted;
            KeyOverlayScalePercent = source.KeyOverlayScalePercent;
            SilentMode = source.SilentMode;
            StickyBackupDirectory = source.StickyBackupDirectory ?? String.Empty;
            DailyContentEnabled = source.DailyContentEnabled;
            SolarTermEnabled = source.SolarTermEnabled;
            AlmanacEnabled = source.AlmanacEnabled;
            WeatherEnabled = source.WeatherEnabled;
            WeatherLocationName = source.WeatherLocationName;
            WeatherLocationAdmin1 = source.WeatherLocationAdmin1;
            WeatherLocationCountry = source.WeatherLocationCountry;
            WeatherLatitude = source.WeatherLatitude;
            WeatherLongitude = source.WeatherLongitude;
            WeatherTimezone = source.WeatherTimezone;
            ZodiacSign = PetSettingRules.NormalizeZodiacSign(
                source.ZodiacSign);
            UserBirthdayMonth = source.UserBirthdayMonth;
            UserBirthdayDay = source.UserBirthdayDay;
            LastDailyBriefingDate = source.LastDailyBriefingDate;
            DailyLedgerDate = source.DailyLedgerDate;
            DailyLedgerDaypartsMask = Math.Max(0,
                source.DailyLedgerDaypartsMask);
            DailyLedgerUsedMeaningfulIds =
                source.DailyLedgerUsedMeaningfulIds ?? String.Empty;
            SetReminders(source.Reminders);
        }
    }
}
