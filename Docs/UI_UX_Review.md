# GalaxyStrike — Rà soát UI/UX (2026-12-08)

Chụp trong Play Mode, Game view 1080x1920 (dọc). Ảnh ở [Docs/UIReview](UIReview/).
Chia 2 phần: **A. Art cần tạo/vẽ lại bằng ChatGPT**, **B. UX/code Claude sửa**.
Ưu tiên: 🔴 cao · 🟡 vừa · ⚪ thấp.

Vấn đề lớn nhất: **game đang có 3 "phong cách" UI trộn lẫn**
1. Khung xanh neon sci-fi bóng bẩy (Home, Task, Collection, Backpack, Skill Lab, Pilots, Settings, Pause, Revive) — đẹp, giữ làm chuẩn.
2. Khung xám đen + ruy băng đỏ/tím (Battle Victory / Battle Defeat) — lệch tông.
3. **Placeholder phẳng**: hình chữ nhật viền mảnh, chữ font mặc định (Gift, Starter Pack, Special Offer, Battle Pass, Daily Reward, Gold Dungeon, Map, Leaderboard, nút REFRESH xanh trong trận).

→ Việc #1 là kéo nhóm 3 về cùng ngôn ngữ với nhóm 1.

---

## A. Art cần làm bằng ChatGPT

Style chung cho mọi prompt (theo art direction đã chốt): *2D cartoon, glossy cel-shaded 2 tông, viền đen dày, ít chi tiết — không đinh tán/ốc vít/mảnh vỡ, khung xanh neon sci-fi cùng họ với popup Task/Collection hiện tại, nền trong suốt (PNG alpha)*. Gửi kèm ảnh màn hình hiện tại làm tham chiếu bố cục.

| # | Ưu tiên | Màn | Cần gì | Ảnh hiện tại |
|---|---|---|---|---|
| A1 | ✅ | Popup bán hàng (Starter Pack, Special Offer) | Card gói hàng thật: ảnh đống coin/gem to, nhãn giá, ribbon "-50%"/"BEST VALUE", nút giá xanh lá. Thay cho 2 ô chữ nhật phẳng | StarterPackPopup.png, SpecialOffer_Popup.png |
| A2 | 🔴 | Daily Reward | Dải 7 ô ngày to rõ (ô đã nhận có dấu tick, ô hôm nay sáng + viền vàng, ngày 7 là rương lớn). Hiện các ô quá nhỏ, chữ không đọc được | DailyPopup.png |
| A3 | ✅ | Battle Pass | Track 2 hàng Free/Premium dạng ô thưởng nối tiếp, ổ khoá, thanh XP dạng ống neon, banner mùa. Hiện chỉ là 3 dòng chữ | BattlePass_Popup.png |
| A4 | 🔴 | Gift popup | Rương quà mở nắp + tia sáng, khung nội dung thay ô vuông phẳng | GiftPopup.png |
| A5 | ✅ | Nút REFRESH (chọn skill) | Nút cùng bộ với nút RESUME/REVIVE (bo tròn, bóng, icon xoay vòng) — hiện là ô xanh phẳng mặc định | g3.png |
| A6 | 🟡 | Victory / Defeat | Vẽ lại khung theo tông xanh neon (giữ ruy băng nhưng đổi panel xám đen → panel xanh đậm như Pause). Một bộ dùng chung, chỉ đổi màu ruy băng (vàng = thắng, tím/đỏ = thua) | victory.png, gameover.png |
| A7 | 🟡 | Campaign Map | Nền bản đồ có đường đi cong nối các hành tinh, node màn (đã qua có sao, đang mở phát sáng, khoá có ổ khoá), panel "STAGE xx / PLAY STAGE" cùng bộ khung neon. Hiện là cột dọc thẳng + nhiều khoảng trống | tabMap.png |
| A8 | 🟡 | Leaderboard | Bục podium top 1-2-3, khung dòng hạng, ảnh minh hoạ cho trạng thái Offline (thay dòng chữ cyan font mặc định) | tabLeaderboard.png |
| A9 | ✅ | Gold Dungeon popup | Khung popup đúng chuẩn (tiêu đề đang dính sát viền), nút ENTER đặc màu vàng có icon vé | golddungeon.png |
| A10 | 🟡 | Bottom nav | Thêm chữ dưới icon (Shop / Upgrade / Home / Map / Rank) hoặc vẽ lại icon dễ hiểu hơn — icon bánh răng+mũi tên khó đoán là "Upgrade" | home.png |
| A11 | ✅ | HUD trong trận | Thanh máu (HP) to rõ có icon trái tim/khiên đặt dưới đáy hoặc góc trên; nút Pause (icon ‖) thay icon bánh răng | g2.png |
| A12 | ⚪ | Equipment | 4 ô slot trống có silhouette (súng, giáp, động cơ, rune), khung so sánh chỉ số. Hiện rất trống | equipment.png |
| A13 | ⚪ | Backpack / Collection | Ảnh "empty state" (túi rỗng / chưa phát hiện) để lấp khoảng trống lớn phía dưới | BackpackPanel.png, Collection_Board.png |

---

## B. UX / code Claude sửa

### Trong trận (GameScene)
| # | Ưu tiên | Vấn đề | Đề xuất |
|---|---|---|---|
| B1 | 🔴 | Popup "LEVEL UP – Choose a skill" bật quá dày: Lv.2 sau ~3 kill, Lv.5 ở wave 3, Lv.7 ở wave 8 → bị ngắt liên tục, trận đầu chưa kịp bay đã phải chọn | Tăng đường cong XP (`RunSkills`), level 1→2 cần nhiều kill hơn; không bật popup trong 3-5 giây đầu trận |
| B2 | 🔴 | HUD dùng block **profile tài khoản** (avatar, "Lv. 2 Ace Pilot") cạnh "Lv.5" của trận → 2 con số level khác nhau, người chơi rối | Bỏ profile khỏi HUD; chỗ đó đặt thanh HP + level trận |
| B3 | 🔴 | HP (`HULL 5/5`) chữ nhỏ, mờ, góc dưới-trái → bị ngón tay che, gần như không thấy | Thanh HP lớn, đổi màu/rung khi mất máu (cần art A11) |
| B4 | 🔴 | Chữ "LEVEL UP!" màu xanh của `BattleFeedbackHUD` hiện **đè sau** popup chọn skill (ló ra quanh nút REFRESH); chữ "NEW HOSTILES INBOUND"/"AUTO FIRE ACTIVE" chồng dưới tiêu đề | Ẩn/hoãn banner khi overlay chọn skill đang mở |
| B5 | 🟡 | Tiến độ wave hiện 3 lần: "Wave 4/10" trên cùng, "4/10" + thanh dọc bên trái có "B" | Giữ 1 chỗ (thanh dọc có mốc Boss), bỏ chữ trùng |
| B6 | 🟡 | Thanh wave dọc (`WaveTrackHUD`) vẫn hiện **trên** panel Victory/Defeat/Revive | Ẩn khi trận kết thúc hoặc hạ sort order |
| B7 | 🟡 | Nút Pause là icon bánh răng (Settings) | Icon pause ‖ |
| B8 | 🟡 | Popup "GAME OVER – Continue the fight?" thực ra là màn Revive; tiêu đề "Game Over" khiến người chơi tưởng đã thua hẳn rồi bấm Skip | Đổi tiêu đề "REVIVE?"; thêm đồng hồ đếm ngược 5-10s; nút Revive mờ + ghi chú khi không đủ coin |
| B9 | 🟡 | Victory/Defeat: nút **"Confirm"** không rõ nghĩa (thực tế = về Home) | Đổi "Home" + icon nhà |
| B10 | 🟡 | Pause có cả nút X và RESUME (trùng); MAIN MENU thoát luôn không hỏi | Bỏ X hoặc để X = Resume; thêm xác nhận "Thoát trận? Mất tiến độ" |
| B11 | ⚪ | Defeat có "Recommended Skills" nhưng không bấm được | Bấm → mở Skill Lab |

### Home & popup
| # | Ưu tiên | Vấn đề | Đề xuất |
|---|---|---|---|
| B12 | ✅ | Starter Pack / Special Offer không có giá, không mua được tại chỗ, chỉ "Select a pack to view it in the Shop" → thêm 1 bước, giảm chuyển đổi | Nút giá mua trực tiếp trong popup (dùng `IapPurchaseService`); Special Offer cần đồng hồ đếm ngược + % giảm |
| B13 | 🔴 | Chữ tràn/đè khắp nơi: Skill Lab & Pilots nút "UNLOCK 3,000 COINS" 2 dòng bị bóp; Collection tên quái bị cắt ("DRONE FIGHTER", "HEAVY CRUISER"); Backpack "COINS 591" chạm viền, thanh "Select an item…" đè núm; Store chữ "SUPPLY CRATE" đè lên hình rương; Task "Destroy 50 enemies" sát icon coin | Bật auto-size TMP (đã có `TmpOverflow`) cho các label này; nới rộng nút |
| B14 | 🟡 | Pilots: mỗi pilot khoá có 2 nút "LOCKED" + "UNLOCK …" (trùng) | Bỏ nút LOCKED, chỉ giữ nút Unlock (mờ nếu không đủ tiền) |
| B15 | ✅ | Nút mua không đủ tiền (Tech Crate 30 gem khi có 20, unlock skill 800…) chỉ xám, không giải thích | Bấm vào → toast "Thiếu X gem" + nút đi Shop |
| B16 | 🟡 | Home: PLAY + mũi tên trái/phải + 2 nút Campaign/Challenge → không rõ mũi tên đổi tàu hay đổi chế độ | Mũi tên đặt cạnh tàu (đổi tàu); Campaign/Challenge là toggle có trạng thái chọn rõ |
| B17 | 🟡 | 10 nút sidebar (Gift, Starter, Battle Pass, Offer, Backpack, Collection, Missions, Daily, Skill Lab, Gold Dungeon) chữ rất nhỏ, ngang hàng nhau | Gom bớt: Gift/Daily/Missions vào 1 cụm; Skill Lab + Gold Dungeon thành nút to cạnh PLAY |
| B18 | 🟡 | "Login Day 1/7" nằm cả trong Task lẫn Daily Reward | Giữ ở Daily Reward |
| B19 | 🟡 | Map: hiện "STAGE 02 READY" nhưng stage 01 bị khuất dưới; khoảng trống lớn | Tự cuộn tới stage hiện tại; node màn bấm được để xem thưởng |
| B20 | ⚪ | Avatar mở màn Pilots — không ai đoán được | Thêm nút "Pilots" riêng hoặc tooltip/badge trên avatar |
| B21 | ⚪ | Settings thiếu: rung (Haptics đã có trong code), ngôn ngữ, phiên bản, cloud save/đăng nhập | Thêm toggle Haptics + dòng version |
| B22 | ⚪ | Top bar: icon năng lượng đè lên số "30" | Chỉnh layout |

---

## Đã sửa (2026-12-08)
- **B1** Đường cong XP mới (`RunSkillCatalog.ExpToNext`): wave 8 còn Lv.4 (trước Lv.7); thẻ đầu trận chờ 6s.
- **B2/B3** Khối góc trái HUD thật ra là thanh máu + số stage → nhãn đổi thành "HP", thanh xanh lá / đỏ khi ≤1/3 máu. Chưa có art HP mới (A11).
- **B4** Bỏ chữ "LEVEL UP!" bay trên tàu; thông báo wave ẩn khi game dừng.
- **B13** Chữ nút Skill Lab / Pilots có lề trong, tên Collection tự co, rương Store chừa khe cho tên. Task/Backpack chưa chỉnh (Backpack lệch số là do cách chụp, không phải lỗi).
- **A5** Nút REFRESH dùng lại art `GameOver/GO_Btn_Replay` (qua `RunSkillArtSO.rerollButton`).
- **A11 (phần icon)** Icon tim `Upgrade/upg_maxhp` thay nhãn "HP" ở thanh máu HUD. Thanh máu HUD cao thêm 30% (chỉnh sẵn trong GameScene, `PlayerProfile_Block/Bar`).
- **B7** Nút Pause trong trận: art mới `Pause/HUD_Btn_Pause.png` (ChatGPT).
- **A1/B12** Starter Pack & Special Offer: card dùng khung `Popup/Card_Panel` (9-slice, ChatGPT), giá hiện bên phải, bấm gói là mua luôn (`IapPurchaseService.Purchase`), có nhãn badge (vd BEST VALUE) và toast kết quả. Special Offer có đồng hồ đếm ngược 48h (lặp lại khi hết) + nhãn "x2" (`offerHours`, `bonusPercent` trên `ShopPacksPopupController`; chỉ bật ở `SpecialOfferPopupController`). Starter Pack giữ nguyên. Ưu đãi là gói x2: nhận gấp đôi coin/gem cùng giá (giá store đặt trên Play Console nên code không đổi được); popup hiện số gốc gạch ngang + số mới (`IapPurchaseService.Purchase(id, bonusPercent)`).
- **A2** Daily Reward: 2 hàng ô ngày to (ngày 7 rộng gấp đôi, icon rương), mỗi ô ghi coin + gem; bỏ 2 thẻ lớn trùng thông tin.
- **A3** Battle Pass: track Free/Premium — mỗi mốc gồm thẻ Free | nút số tier (sáng xanh khi đạt, có đường nối dọc) | thẻ Premium (mờ khi chưa mở). Premium mở bằng 300 gem/mùa (`BattlePassRewards.PremiumTiers`, `PremiumCostGems`), phần đã nhận reset theo mùa; badge thông báo tính cả mốc Premium. Khung holo + nút X cartoon (lưu trong HomeScene). Chưa có: thanh XP ống neon, banner mùa, icon ổ khoá; hàng tier dựng bằng code (chưa bake vào scene).
- **A4** Gift: rương quà `Popup/Gift_Chest.png` (ChatGPT) trong khung `Card_Panel`.
- **A6/B9** Victory/Defeat: giữ tông xám cũ (người dùng không thích bản xanh bóng). Bảng "Battle Victory"/"Battle Defeat" giờ được dựng sẵn trong GameScene (`VictoryPanel/BattleResult`, `DefeatPanel/BattleResult`) để sửa trực tiếp trong editor; lúc chạy `BattleResultView` chỉ đổ số liệu vào (thiếu thì tự dựng bằng code). Chữ dùng chung `BR_TextOutline.mat`.
- **A7/B19** Campaign Map: hành tinh xếp uốn lượn trái/phải, đoạn nối tự xoay theo; màn hiện tại cuộn tới ~40% từ đáy; header + panel STAGE dùng `Card_Panel`.
- **A8** Leaderboard offline: hình minh hoạ `Leaderboard/LB_Offline.png` (ChatGPT) + nút SIGN IN (chỉ hiện khi bản build có Google Play Games). Chưa làm bục podium top 3.
- **B5** Bỏ số "4/10" trên thanh wave dọc; số wave chỉ còn ở thanh trên cùng.
- **B6** Thanh wave dọc ẩn khi game dừng (Pause, Revive, chọn thẻ) và khi trận đã xong.
- **B8 (phần code)** Revive: nút SKIP đếm ngược 8s rồi tự bỏ qua (dừng đếm khi đang xem quảng cáo); thiếu Coin thì giá đỏ + nút Revive tối đi. Tiêu đề "GAME OVER" là ảnh, chưa đổi (cần art mới).
- **B10** Pause: X vốn đã = Resume. MAIN MENU phải bấm 2 lần trong 3s (lần đầu hiện toast cảnh báo mất tiến độ); bỏ lệnh `LoadMainMenu` gắn sẵn trong prefab.
- **B11** Defeat: bấm dòng "Recommended Skills" -> về Home và tự mở Skill Lab (`SkillLabPanelUI.OpenOnHomeLoad`).
- **B14** Pilots: pilot còn khoá chỉ hiện nút UNLOCK (bỏ nút LOCKED trùng).
- **B15** Thiếu tiền: nút mua vẫn bấm được (Shop, Tech Crate, Skill Lab, Pilots, Equipment) và toast `Toast.NotEnough` ghi rõ giá, số dư, gợi ý vào Shop. Toast thiếu tiền có nút SHOP: đóng panel `*_Overlay` đang mở rồi chuyển sang tab Shop (`Toast.OpenShop`).
- **B16** Home: mũi tên đổi tàu dời lên ngang bệ tàu; Campaign/Challenge thành nút chọn chế độ (chế độ đang chọn sáng + to, nút kia tối), PLAY là nút duy nhất vào trận.
- **B17 (một phần)** Sidebar xếp theo nhóm: trái = quà/ưu đãi (Gift, Daily, Starter Pack, Battle Pass, Special Offer), phải = tiến trình (Backpack, Collection, Missions, Skill Lab, Gold Dungeon), 5/5. Chữ dưới icon nằm trong ảnh nên chưa phóng to được (cần art).
- **B18** Bỏ dòng "Login today" khỏi Task Daily; thưởng đăng nhập chỉ nhận ở Daily Reward.
- **B19** Map: chạm hành tinh = chọn màn, bảng STAGE hiện thêm dòng REWARD (coin/gem/EXP, tính theo lần đầu / chơi lại / đã 3 sao); chạm lại hoặc bấm nút mới vào trận.
- **A10** Bottom nav: đã thử thêm chữ dưới icon rồi bỏ theo ý người dùng (không cần thiết). Giữ nguyên icon.
- **A12/A13** Backpack và Equipment: hình minh hoạ thùng hàng trống + drone (`Resources/UI/EmptyState/EmptyCargo.png`, ChatGPT) kèm gợi ý cách kiếm thêm, hiện ở đáy danh sách khi còn đủ chỗ trống (`EmptyStateArt`). Collection cũng đã gắn.
- **B20** Avatar có nhãn "PILOTS" để biết bấm vào mở bảng Phi công.
- **B21** Settings: thêm hàng VIBRATION (icon `Pause/PAU_Icon_Vibration.png`, ChatGPT) ở cả Home và Pause, dòng phiên bản ở Settings của Home; khung Settings cao hơn cho đủ chỗ. Chưa có ngôn ngữ / cloud save.
- **B22** Top bar: số năng lượng tách khỏi tia sét, hiện "8/30" + đồng hồ hồi nhỏ bên dưới.
- **B8** Bỏ khung "GAME OVER" cũ (người dùng chỉ dùng Battle Defeat): lời mời hồi sinh giờ nằm ngay trên bảng Battle Defeat xám — số liệu trận phía trên, "CONTINUE THE FIGHT?" + nút REVIVE (coin) / WATCH AD cạnh nhau + SKIP (đếm ngược) thay chỗ Confirm/Replay; bỏ qua thì hiện lại Confirm/Replay. Nhóm `Revive_Actions` dựng sẵn trong `DefeatPanel/BattleResult/Content`.
- **A11** Thanh máu trong trận: dòng trên thanh hiện "HP 3/4" (xanh lá / đỏ khi ≤1/3) thay tên phi công; mất máu thì thanh rung nhẹ.
- **A13 (Collection)** Tab My Ships có hình minh hoạ + "Unlock more ships in the Shop." ở khoảng trống dưới.
- **B13 (Task)** Tên nhiệm vụ dài tự co chữ và không chạm icon thưởng.
- **Lỗi phát hiện thêm** Backpack (và vài bảng dựng bằng code) đôi khi gắn vào canvas lồng `TopBar_Panel` nên bị che, bấm Backpack không thấy gì. Sửa: dùng `rootCanvas`.
- **A9** Gold Dungeon: tiêu đề hẹp lại, nút ENTER dùng nút xanh lá có icon play (`Pause/PAU_Btn_Resume`, qua `GoldDungeonArt.enterButton`).

## Thứ tự làm đề xuất
1. **B1–B4, B13** (Claude, chỉ code/layout, không cần art) — tác động lớn nhất tới cảm giác chơi.
2. **A5, A11 + B3, B7** (nút Refresh, HUD HP, nút pause).
3. **A1–A4 + B12** (nhóm popup bán hàng/phần thưởng — đang là placeholder rõ nhất, liên quan doanh thu).
4. **A6–A9** (Victory/Defeat, Map, Leaderboard, Gold Dungeon) rồi các mục ⚪.

## Chưa kiểm tra
LoadingScene, LootBox mở rương, Shop các tab Weapons/Items/Gems/Coins, popup LEVEL UP tài khoản, màn boss, Ads consent, kích thước màn khác (tablet, tai thỏ).

## Đợt khung holo (12/2026)

- Nút REFRESH / REVIVE / WATCH AD / SKIP / RESUME / MAIN MENU / ENTER: nút bo tròn 1 viền (ChatGPT), bỏ ốc vít.
- Khung holo (kính xanh ngọc, 2 hành tinh ở góc) cho Settings, Pause, Gold Dungeon, Backpack, Equipment, Pilots, Skill Lab; nút X tròn đỏ kiểu cartoon; tiêu đề PAUSED / SETTINGS kiểu kính holo.
- Battle Pass dùng chung khung holo.
- Thanh máu HUD cao thêm 30% (A11); toast thiếu tiền có nút SHOP (B15); đồng hồ ưu đãi Special Offer (A1); Battle Pass Free/Premium (A3).
- Equipment, Pilots, Skill Lab, Gold Dungeon, bảng mở rương Loot Box, bảng chọn kỹ năng: có bản dựng sẵn trong scene để chỉnh bố cục (`BakedLayout`).
