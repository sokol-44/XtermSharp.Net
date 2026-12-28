#nullable disable // Vendored XtermSharp body: pre-nullable upstream code (see CONTRIBUTING.md).
using System;

namespace XtermSharp.Net
{
    /// <summary>
    /// C0 control-code constants and C1 control-sequence helpers used by the terminal parser and input encoder.
    /// </summary>
    internal struct ControlCodes
    {
        /// <summary>Null (NUL, 0x00).</summary>
        public static uint NUL = 0x00;
        /// <summary>Bell (BEL, 0x07).</summary>
        public static uint BEL = 0x07;
        /// <summary>Backspace (BS, 0x08).</summary>
        public static uint BS = 0x08;
        /// <summary>Horizontal tab (HT, 0x09).</summary>
        public static uint HT = 0x09;
        /// <summary>Line feed (LF, 0x0A).</summary>
        public static uint LF = 0x0a;
        /// <summary>Vertical tab (VT, 0x0B).</summary>
        public static uint VT = 0x0b;
        /// <summary>Form feed (FF, 0x0C).</summary>
        public static uint FF = 0x0c;
        /// <summary>Carriage return (CR, 0x0D).</summary>
        public static uint CR = 0x0d;
        /// <summary>Shift out (SO, 0x0E).</summary>
        public static uint SO = 0x0e;
        /// <summary>Shift in (SI, 0x0F).</summary>
        public static uint SI = 0x0f;
        /// <summary>Cancel (CAN, 0x18).</summary>
        public static uint CAN = 0x18;
        /// <summary>Substitute (SUB, 0x1A).</summary>
        public static uint SUB = 0x1a;
        /// <summary>Escape (ESC, 0x1B).</summary>
        public static uint ESC = 0x1b;
        /// <summary>Space (SP, 0x20).</summary>
        public static uint SP = 0x20;
        /// <summary>Delete (DEL, 0x7F).</summary>
        public static uint DEL = 0x7f;

        /// <summary>Gets or sets a value indicating whether 8-bit C1 controls are emitted.</summary>
        public bool Send8bit { get; set; }

        /// <summary>Padding character (PAD).</summary>
        public string PAD { get { return Send8bit ? "\u0080" : "\u001b@"; } }
        /// <summary>High octet preset (HOP).</summary>
        public string HOP { get { return Send8bit ? "\u0081" : "\u001bA"; } }
        /// <summary>Break permitted here (BPH).</summary>
        public string BPH { get { return Send8bit ? "\u0082" : "\u001bB"; } }
        /// <summary>No break here (NBH).</summary>
        public string NBH { get { return Send8bit ? "\u0083" : "\u001bC"; } }
        /// <summary>Index (IND).</summary>
        public string IND { get { return Send8bit ? "\u0084" : "\u001bD"; } }
        /// <summary>Next line (NEL).</summary>
        public string NEL { get { return Send8bit ? "\u0085" : "\u001bE"; } }
        /// <summary>Start of selected area (SSA).</summary>
        public string SSA { get { return Send8bit ? "\u0086" : "\u001bF"; } }
        /// <summary>End of selected area (ESA).</summary>
        public string ESA { get { return Send8bit ? "\u0087" : "\u001bG"; } }
        /// <summary>Horizontal tab set (HTS).</summary>
        public string HTS { get { return Send8bit ? "\u0088" : "\u001bH"; } }
        /// <summary>Horizontal tab with justification (HTJ).</summary>
        public string HTJ { get { return Send8bit ? "\u0089" : "\u001bI"; } }
        /// <summary>Vertical tab set (VTS).</summary>
        public string VTS { get { return Send8bit ? "\u008a" : "\u001bJ"; } }
        /// <summary>Partial line down (PLD).</summary>
        public string PLD { get { return Send8bit ? "\u008b" : "\u001bK"; } }
        /// <summary>Partial line up (PLU).</summary>
        public string PLU { get { return Send8bit ? "\u008c" : "\u001bL"; } }
        /// <summary>Reverse index (RI).</summary>
        public string RI { get { return Send8bit ? "\u008d" : "\u001bM"; } }
        /// <summary>Single shift 2 (SS2).</summary>
        public string SS2 { get { return Send8bit ? "\u008e" : "\u001bN"; } }
        /// <summary>Single shift 3 (SS3).</summary>
        public string SS3 { get { return Send8bit ? "\u008f" : "\u001bO"; } }
        /// <summary>Device control string (DCS).</summary>
        public string DCS { get { return Send8bit ? "\u0090" : "\u001bP"; } }
        /// <summary>Private use 1 (PU1).</summary>
        public string PU1 { get { return Send8bit ? "\u0091" : "\u001bQ"; } }
        /// <summary>Private use 2 (PU2).</summary>
        public string PU2 { get { return Send8bit ? "\u0092" : "\u001bR"; } }
        /// <summary>Set transmit state (STS).</summary>
        public string STS { get { return Send8bit ? "\u0093" : "\u001bS"; } }
        /// <summary>Cancel character (CCH).</summary>
        public string CCH { get { return Send8bit ? "\u0094" : "\u001bT"; } }
        /// <summary>Message waiting (MW).</summary>
        public string MW { get { return Send8bit ? "\u0095" : "\u001bU"; } }
        /// <summary>Start of protected area (SPA).</summary>
        public string SPA { get { return Send8bit ? "\u0096" : "\u001bV"; } }
        /// <summary>End of protected area (EPA).</summary>
        public string EPA { get { return Send8bit ? "\u0097" : "\u001bW"; } }
        /// <summary>Start of string (SOS).</summary>
        public string SOS { get { return Send8bit ? "\u0098" : "\u001bX"; } }
        /// <summary>Single graphic character introducer (SGCI).</summary>
        public string SGCI { get { return Send8bit ? "\u0099" : "\u001bY"; } }
        /// <summary>Single character introducer (SCI).</summary>
        public string SCI { get { return Send8bit ? "\u009a" : "\u001bZ"; } }
        /// <summary>Control sequence introducer (CSI).</summary>
        public string CSI { get { return Send8bit ? "\u009b" : "\u001b["; } }
        /// <summary>String terminator (ST).</summary>
        public string ST { get { return Send8bit ? "\u009c" : "\u001b\\"; } }
        /// <summary>Operating system command (OSC).</summary>
        public string OSC { get { return Send8bit ? "\u009d" : "\u001b]"; } }
        /// <summary>Privacy message (PM).</summary>
        public string PM { get { return Send8bit ? "\u009e" : "\u001b^"; } }
        /// <summary>Application program command (APC).</summary>
        public string APC { get { return Send8bit ? "\u009f" : "\u001b_"; } }
    }
}
