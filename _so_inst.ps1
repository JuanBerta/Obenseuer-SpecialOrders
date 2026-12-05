Set-Location 'D:\CarpetaDeJuan\Game Modding\Github Repositories\Obenseuer-SpecialOrders'
dotnet build -c Release -nologo -v q 2>&1 | Select-String -Pattern 'error|Compilaci|Errores' | Out-String
Copy-Item 'bin\Release\Obenseuer-SpecialOrders.dll' 'C:\Program Files (x86)\Steam\steamapps\common\Obenseuer\BepInEx\plugins\Obenseuer-SpecialOrders\Obenseuer-SpecialOrders.dll' -Force
(Get-Item 'C:\Program Files (x86)\Steam\steamapps\common\Obenseuer\BepInEx\plugins\Obenseuer-SpecialOrders\Obenseuer-SpecialOrders.dll') | Select Length,LastWriteTime | Out-String
