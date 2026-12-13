# Original crown plates, measured in illustration units. Export the three independent breakable stones.
param([string]$Destination="$PSScriptRoot/../../Content/Textures/Yunjianzi/Entities")
$ErrorActionPreference="Stop"
Add-Type -AssemblyName WindowsBase,PresentationCore
$colors=@{ink='191317';cut='2A2024';dark='392F33';shade='504347';mid='756365';ash='92807E';light='BAA5A0';rim='DAC5B9';marrow='3B1A22';red='68313A';wine='8D4748';rose='B0635C';fire='E05A46'}
$brush=@{}
foreach($key in $colors.Keys){$brush[$key]=[Windows.Media.SolidColorBrush]::new([Windows.Media.ColorConverter]::ConvertFromString('#'+$colors[$key]))}
function Paint($color,$path,[double]$width=0){
 $pen=$null
 if($width -gt 0){$pen=[Windows.Media.Pen]::new($brush.ink,$width);$pen.LineJoin='Round';$pen.StartLineCap='Round';$pen.EndLineCap='Round'}
 $dc.DrawGeometry($brush[$color],$pen,[Windows.Media.Geometry]::Parse($path))
}
function Wing {
 # The suspended corner of an outer arch.
 Paint dark 'M14,57 L61,84 72,108 48,127 27,106Z' 8
 Paint mid 'M14,57 L61,84 72,108 40,92Z'
 Paint light 'M15,58 L61,84 50,86 37,78Z'
 Paint shade 'M15,58 L40,92 48,124 28,105Z'
 Paint dark 'M82,24 L125,62 121,91 98,79Z' 7
 Paint ash 'M82,24 L125,62 108,59Z'
 Paint shade 'M83,26 L108,59 119,88 99,77Z'
 # Rear inclined obelisk, with inked plane changes.
 Paint dark 'M70,123 L98,104 105,117 140,131 166,176 144,198 94,164Z' 8
 Paint mid 'M70,123 L98,104 105,117 140,131 151,154 107,141Z'
 Paint light 'M70,123 L98,104 105,117 140,131 102,125Z'
 Paint shade 'M70,123 L107,141 144,198 94,164Z'
 Paint cut 'M118,153 L140,162 144,196Z'
 # Bridge the stone masses with two strands of exposed muscle.
 Paint marrow 'M89,158 C144,138 152,207 195,159 C222,131 212,88 249,75 L257,140 C236,159 260,188 226,219 L138,251 C149,196 98,211 89,158Z' 10
 Paint red 'M97,161 C147,149 151,221 214,152 C195,219 128,214 97,161Z'
 Paint wine 'M98,161 C133,148 147,199 179,180 C148,212 120,156 98,161Z'
 Paint rose 'M107,160 Q122,155 145,179 L128,171Z'
 Paint red 'M140,228 C164,202 203,213 217,154 Q248,179 227,212 L169,232Z'
 Paint wine 'M148,222 C182,199 193,223 219,165 Q214,216 177,216Z'
 Paint marrow 'M213,204 C243,155 184,154 237,103 L248,133 C220,159 261,176 230,204Z' 6
 Paint red 'M220,194 C237,168 193,141 237,110 C205,153 251,153 220,194Z'
 Paint wine 'M219,154 Q205,129 237,110 Q219,129 219,154Z'
 # Inner upward tine. Its long inner edge echoes the boss's face.
 Paint dark 'M174,147 L182,89 209,65 212,50 271,9 255,97 225,126 211,165 179,193Z' 9
 Paint mid 'M174,147 L182,89 209,65 212,50 271,9 231,88 206,103 194,146 180,184Z'
 Paint light 'M182,89 L209,65 212,50 271,9 218,66 216,77 195,103 175,146Z'
 Paint rim 'M213,50 L266,14 229,47 213,60Z'
 Paint ash 'M219,68 L264,18 235,71 228,86 206,103Z'
 Paint shade 'M231,88 L270,10 251,86 225,112 211,149 180,189 203,115Z'
 Paint cut 'M205,104 L231,88 213,105 200,135Z'
 Paint ink 'M183,91 L196,96 202,110 193,100Z'
 # A detached stepped slab floats outboard of the large shoulder.
 Paint dark 'M15,156 L67,164 102,204 88,226 48,211Z' 9
 Paint ash 'M15,156 L67,164 102,204 65,189Z'
 Paint light 'M15,156 L67,164 81,181 56,172Z'
 Paint shade 'M15,156 L65,189 87,225 49,209Z'
 Paint ink 'M58,176 L65,189 88,225 66,198Z'
 # Main chisel, underside first, then wide split planes and a worn edge.
 Paint dark 'M36,304 L94,243 127,236 151,208 226,182 275,126 290,211 233,244 169,247 139,274Z' 11
 Paint shade 'M36,304 L94,243 127,236 151,208 226,182 275,126 248,209 172,229 136,257Z'
 Paint mid 'M36,304 L94,243 127,236 151,208 226,182 275,126 244,192 165,222 134,251 87,267Z'
 Paint ash 'M94,243 L127,236 151,208 226,182 275,126 231,190 178,210 155,213 131,242Z'
 Paint light 'M41,300 L94,243 127,236 151,208 224,183 160,211 138,236 97,251Z'
 Paint light 'M226,182 L275,126 247,175 235,178 226,191 199,196Z'
 Paint cut 'M37,304 L136,257 172,229 245,209 208,234 173,240 139,274Z'
 Paint mid 'M246,208 L275,126 289,210 267,190Z'
 Paint ash 'M274,133 L289,210 278,193 270,154Z'
 Paint ink 'M136,258 L152,245 143,269 149,253Z'
 Paint ink 'M181,198 L177,211 168,219 175,208Z'
 # Suspended small chipped tooth below the lintel.
 Paint dark 'M169,271 L219,257 196,287 154,300Z' 7
 Paint mid 'M169,271 L219,257 185,280 154,300Z'
 Paint light 'M169,271 L209,260 181,275Z'
}
function Keystone {
 # The negative space around the garnet remains transparent.
 Paint dark 'M84,9 L159,123 132,162 114,121 84,75 54,122 37,159 10,122Z' 9
 Paint mid 'M84,9 L84,50 44,111 37,158 10,122Z'
 Paint ash 'M84,9 L84,50 44,111 19,122Z'
 Paint light 'M84,10 L66,56 19,122 10,122Z'
 Paint shade 'M84,9 L159,123 131,115 84,50Z'
 Paint ash 'M84,9 L157,120 126,92 114,61Z'
 Paint cut 'M84,50 L131,115 133,157 114,121 84,74Z'
 Paint marrow 'M84,105 L107,159 84,211 61,159Z' 8
 Paint wine 'M84,105 L84,210 61,159Z'
 Paint fire 'M84,123 L84,184 72,159Z'
 Paint rose 'M84,107 L107,159 96,151Z'
 Paint dark 'M15,179 L46,186 84,231 122,186 154,178 113,249 84,302 56,249Z' 9
 Paint mid 'M15,179 L46,186 84,231 84,259 53,218Z'
 Paint light 'M15,179 L46,186 84,231 53,207Z'
 Paint shade 'M84,231 L122,186 154,178 113,223 84,259Z'
 Paint ash 'M122,186 L154,178 111,207Z'
 Paint cut 'M15,179 L53,218 84,259 84,301Z'
 Paint mid 'M84,259 L113,223 84,301Z'
}
function RearPlate {
 Paint dark 'M32,303 L99,228 142,214 208,150 267,132 284,217 219,239 160,249 133,280 Z' 10
 Paint mid 'M32,303 L99,228 142,214 208,150 267,132 218,205 145,237Z'
 Paint light 'M99,228 L142,214 208,150 254,137 146,224 77,255Z'
 Paint shade 'M32,303 L145,237 218,205 284,217 160,249 133,280Z'
 Paint cut 'M141,243 L218,205 267,132 243,204 280,217 224,218Z'
 Paint marrow 'M98,145 Q150,161 177,191 Q221,208 231,117 L249,94 Q268,210 210,228 Q151,240 98,145Z' 8
 Paint red 'M117,160 Q202,245 238,125 Q223,299 117,160Z'
 Paint wine 'M141,186 Q206,247 235,149 Q213,259 141,186Z'
 Paint dark 'M255,33 L248,109 200,168 174,176 206,104Z' 6
 Paint mid 'M255,33 L230,106 174,176 206,104Z'
}
function Flank {
 Paint dark 'M13,36 L89,71 109,118 62,111Z' 9
 Paint ash 'M13,36 L89,71 97,95 49,71Z'
 Paint shade 'M13,36 L49,71 109,118 62,111Z'
 Paint dark 'M12,157 L64,145 109,187 52,194Z' 8
 Paint mid 'M12,157 L64,145 109,187 61,167Z'
 Paint marrow 'M72,99 C101,151 160,88 202,169 L267,188 251,222 129,203Z' 10
 Paint red 'M82,112 Q104,160 140,142 Q201,142 214,191 Q119,215 82,112Z'
 Paint wine 'M91,130 Q132,143 147,137 Q179,141 195,161 Q104,155 91,130Z'
 Paint dark 'M99,22 L186,86 215,168 166,150 127,99Z' 10
 Paint mid 'M99,22 L186,86 215,168 150,99Z'
 Paint light 'M99,22 L186,86 193,114 168,86Z'
 Paint shade 'M99,22 L150,99 166,150 127,99Z'
 Paint dark 'M16,279 L84,210 160,174 253,169 289,106 278,210 210,242 129,241Z' 11
 Paint mid 'M16,279 L84,210 160,174 253,169 289,106 264,192 170,199Z'
 Paint light 'M16,279 L84,210 160,174 253,169 187,184 89,219Z'
 Paint ash 'M253,169 L289,106 270,181 208,192Z'
 Paint shade 'M16,279 L170,199 264,192 194,226 135,229Z'
 Paint dark 'M115,268 L182,254 128,297 81,298Z' 8
 Paint mid 'M115,268 L182,254 125,278 81,298Z'
}
function SideKey {
 Paint dark 'M36,12 L133,84 157,140 132,200 20,126Z' 9
 Paint mid 'M36,12 L133,84 157,140 96,107Z'
 Paint ash 'M36,12 L133,84 120,94Z'
 Paint shade 'M36,12 L96,107 132,200 20,126Z'
 Paint marrow 'M108,146 L135,193 98,230 71,202Z' 7
 Paint rose 'M108,146 L124,190 98,219Z'
 Paint dark 'M13,156 L90,202 142,221 133,305 67,243Z' 9
 Paint mid 'M13,156 L90,202 142,221 83,226Z'
 Paint light 'M13,156 L90,202 142,221 83,212Z'
 Paint shade 'M83,226 L142,221 133,305Z'
}
function RearKey {
 Paint dark 'M84,10 L159,123 125,208 84,303 40,206 10,123Z' 10
 Paint mid 'M84,10 L84,150 10,123Z'
 Paint ash 'M84,10 L66,82 10,123Z'
 Paint shade 'M84,10 L159,123 84,150Z'
 Paint cut 'M84,150 L159,123 84,303Z'
 Paint ink 'M10,123 L84,143 159,123 84,161Z'
 Paint mid 'M40,177 L84,210 128,177 84,244Z' 7
 Paint shade 'M84,210 L128,177 84,244Z'
}

function Export-Stone($name,$width,$mirror){
 $visual=[Windows.Media.DrawingVisual]::new()
 $dc=$visual.RenderOpen()
 $dc.PushTransform([Windows.Media.ScaleTransform]::new(3,3))
 if($mirror){$dc.PushTransform([Windows.Media.ScaleTransform]::new(-1,1,($width/2),0))}
 switch -Wildcard ($name){
  'Keystone' { Keystone }
  'RearKey' { RearKey }
  'SideKey*' { SideKey }
  'Flank*' { Flank }
  'RearWing*' { Wing; RearPlate }
  default { Wing }
 }
 if($mirror){$dc.Pop()}
 $dc.Pop();$dc.Close()
 $bmp=[Windows.Media.Imaging.RenderTargetBitmap]::new(($width*3),960,96,96,[Windows.Media.PixelFormats]::Pbgra32)
 $bmp.Render($visual)
 $enc=[Windows.Media.Imaging.PngBitmapEncoder]::new()
 $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
 $file=[IO.File]::Create("$Destination/TruthCrown$name.png")
 try{$enc.Save($file)}finally{$file.Dispose()}
}
Export-Stone Left 300 $false
Export-Stone Right 300 $true
Export-Stone Keystone 168 $false


Export-Stone RearKey 168 $false
Export-Stone RearWingL 300 $false
Export-Stone RearWingR 300 $true
Export-Stone FlankE 300 $false
Export-Stone FlankW 300 $true
Export-Stone SideKeyE 168 $false
Export-Stone SideKeyW 168 $true
