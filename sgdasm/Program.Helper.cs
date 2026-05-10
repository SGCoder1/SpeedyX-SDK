using System;
using System.Collections.Generic;
using System.CommandLine.Parsing;
using System.Globalization;
using System.Text;

namespace sgdasm
{
    partial class Program
    {
        static int argp_offs_spec(ArgumentResult r)
        {
            bool flatSpecified = r.GetValue<bool>("--flat");

            if (r.Tokens.Count == 0)
            {
                r.AddError("Flat binaries must specify a .text and .data section RVA.");
                return default;
            }

            Token t = r.Tokens[0];
            string rawNum = t.Value;
            NumberStyles style = NumberStyles.None;

            if (rawNum.StartsWith("0x"))
            {
                style = NumberStyles.AllowHexSpecifier;
                rawNum = rawNum.Remove(0, 2);
            }

            if (!int.TryParse(rawNum, style, null, out int value))
            {
                r.AddError("Section offset must be an integer or hex number.");
                return default;
            }

            if (!flatSpecified)
            {
                r.AddError("Must specify as a flat binary if providing a .text and .data section offset.");
                return default;
            }

            return value;
        }

    }
}
