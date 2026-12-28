using System;
using System.Drawing;
using System.Windows.Forms;

namespace StartWechatTray
{
    internal static class TrayIconFactory
    {
        internal static Icon Create()
        {
            try
            {
                Icon embeddedIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (embeddedIcon != null)
                {
                    return embeddedIcon;
                }
            }
            catch (ArgumentException)
            {
            }
            catch (System.IO.IOException)
            {
            }

            return (Icon)SystemIcons.Application.Clone();
        }
    }
}
