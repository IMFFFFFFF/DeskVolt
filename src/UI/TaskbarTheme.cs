using System;
using Microsoft.Win32;

namespace DeskVolt
{
    public static class TaskbarTheme
    {
        public static bool IsLight
        {
            get
            {
                try
                {
                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                        @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                    {
                        if (key == null) return false;
                        object value = key.GetValue("SystemUsesLightTheme");
                        if (value is int) return (int)value != 0;
                    }
                }
                catch { }
                return false;
            }
        }
    }
}
