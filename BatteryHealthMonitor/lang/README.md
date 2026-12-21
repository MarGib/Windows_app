# Adding Custom Languages (`lang/*.lang`)

BatteryHealthMonitor includes **10 built-in languages** (`EN`, `PL`, `DE`, `FR`, `IT`, `ES`, `NL`, `PT`, `CS`, `UK`) so the single `.exe` stays portable with zero extra files.

To add **your own language** (or override any translation) without recompiling:

1. Create a `lang` folder next to `BatteryHealthMonitor.exe`.
2. Copy `template.lang.example` into `lang/<code>.lang` (for example `lang/sv.lang` for Swedish or `lang/ja.lang` for Japanese).
3. Translate the values after `=` (save as **UTF-8**).
4. Restart the app — your language automatically appears in the header dropdown!
