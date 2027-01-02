using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using AnyUi;

namespace AasxPackageLogic
{
    public static class IconPool
    {
        public static AnyUiImageSourceFont Delete = new("uc", "\u2a09", AnyUiIconColor.Delete);
        public static AnyUiImageSourceFont Add = new("uc", "\uff0b", AnyUiIconColor.Normal);
        public static AnyUiImageSourceFont ClearAll = new("uc", "\u232b", AnyUiIconColor.Normal);
        public static AnyUiImageSourceFont AddExisting = new("uc", "\uff0b", AnyUiIconColor.Normal);
        public static AnyUiImageSourceFont AddRecursive = new("uc", "\u25a4", AnyUiIconColor.Normal);
        public static AnyUiImageSourceFont AddKnown = new("uc", "\uff0b", AnyUiIconColor.Normal);
        public static AnyUiImageSourceFont AddEclass = new("uc", "\uff0b", AnyUiIconColor.Normal);
        public static AnyUiImageSourceFont AddPreset = new("uc", "\u2248", AnyUiIconColor.Normal);
        public static AnyUiImageSourceFont AddBlank = new("uc", "\uff0b", AnyUiIconColor.Normal);
        
        public static AnyUiImageSourceFont Jump = new("uc", "\u21a6", AnyUiIconColor.Normal);
        public static AnyUiImageSourceFont Link = new("uc", "\U0001f517", AnyUiIconColor.Normal);
        
        public static AnyUiImageSourceFont CopyToClipboard = new("uc", "\u29c9", AnyUiIconColor.Normal);
        
        public static AnyUiImageSourceFont MoveUp = new("uc", "\u25b2", AnyUiIconColor.Normal);
        public static AnyUiImageSourceFont MoveDown = new("uc", "\u25bc", AnyUiIconColor.Normal);
        public static AnyUiImageSourceFont MoveTop = new("uc", "\u21a5", AnyUiIconColor.Normal);
        public static AnyUiImageSourceFont MoveBottom = new("uc", "\u21a7", AnyUiIconColor.Normal);

        public static AnyUiImageSourceFont Cut = new("uc", "\u2702", AnyUiIconColor.Normal);
        public static AnyUiImageSourceFont Copy = new("uc", "\u29c9", AnyUiIconColor.Normal);
        public static AnyUiImageSourceFont Paste = new("uc", "\U0001f4cb", AnyUiIconColor.Normal);
        public static AnyUiImageSourceFont PasteMultiple = new("uc", "\u2a39", AnyUiIconColor.Normal);
        public static AnyUiImageSourceFont PasteAbove = new("uc", "\U0001f4cb", AnyUiIconColor.Normal);
        public static AnyUiImageSourceFont PasteBelow = new("uc", "\U0001f4cb", AnyUiIconColor.Normal);
        public static AnyUiImageSourceFont PasteInto = new("uc", "\U0001f4cb", AnyUiIconColor.Normal);

        public static AnyUiImageSourceFont MoreVert = new("uc", "\u22ee", AnyUiIconColor.Normal);
        
        public static AnyUiImageSourceFont FixText = new("uc", "\u2714", AnyUiIconColor.Normal);
        public static AnyUiImageSourceFont MultiLineEdit = new("uc", "\u2261", AnyUiIconColor.Normal);

        public static AnyUiImageSourceFont Generate = new("uc", "\U0001f6e0", AnyUiIconColor.Normal);
        public static AnyUiImageSourceFont Migrate = new("uc", "\u27f4", AnyUiIconColor.Normal);
        public static AnyUiImageSourceFont Rename = new("uc", "\u270e", AnyUiIconColor.Normal);

        public static AnyUiImageSourceFont LoadFresh = new("uc", "\U0001f503", AnyUiIconColor.Normal);
        public static AnyUiImageSourceFont Save = new("uc", "\U0001f4be", AnyUiIconColor.Normal);
        public static AnyUiImageSourceFont Close = new("uc", "\u274c", AnyUiIconColor.Normal);
        public static AnyUiImageSourceFont Print = new("uc", "\u2699", AnyUiIconColor.Normal);
        public static AnyUiImageSourceFont Upload = new("uc", "\U0001f879", AnyUiIconColor.Normal);

        public static AnyUiImageSourceFont FileOpen = new("uc", "\U0001f4be", AnyUiIconColor.Normal);

        public static AnyUiImageSourceFont Refresh = new("uc", "\u21bb", AnyUiIconColor.Normal);
        
        public static AnyUiImageSourceFont IecOrg = new("uc", "\U0001f50c", AnyUiIconColor.Normal);
        public static AnyUiImageSourceFont EclassOrg = new("uc", "\u2635", AnyUiIconColor.Normal);
        public static AnyUiImageSourceFont AutoDetect = new("uc", "\u26ef", AnyUiIconColor.Normal);
        public static AnyUiImageSourceFont CreateNew = new("uc", "\U0001f516", AnyUiIconColor.Normal);

        public static AnyUiImageSourceFont Query = new("uc", "\u26cb", AnyUiIconColor.Normal);

        public static AnyUiImageSourceFont ContextMenuDropDown = new("uc", "\u25bd", AnyUiIconColor.Normal);

        // CLAUDE: symbols in front of hint texts, for recommendations and errors
        public static AnyUiImageSourceFont HintNotice = new("uc", "\u24d8", AnyUiIconColor.Normal);
        public static AnyUiImageSourceFont HintHigh = new("uc", "\u26a1", AnyUiIconColor.Normal);

    }
}
