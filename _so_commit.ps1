Set-Location 'D:\CarpetaDeJuan\Game Modding\Github Repositories\Obenseuer-SpecialOrders'
git add Plugin CHANGELOG.md _so_inst.ps1 _so_commit.ps1
git commit -q -m "Special Orders 1.0.8: list the furniture shop next to a trader (and the trader next to a furniture shop)" -m "Co-Authored-By: Claude Sonnet 5.5 <noreply@anthropic.com>" -m "Claude-Session: https://claude.ai/code/session_01CAXqKQgAnv5yfQR1LGZczG"
$ErrorActionPreference='Continue'
git push origin HEAD 2>&1 | Out-String
git log --oneline | Select-Object -First 1
