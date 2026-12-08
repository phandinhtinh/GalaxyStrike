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
| A1 | 🔴 | Popup bán hàng (Starter Pack, Special Offer) | Card gói hàng thật: ảnh đống coin/gem to, nhãn giá, ribbon "-50%"/"BEST VALUE", nút giá xanh lá. Thay cho 2 ô chữ nhật phẳng | StarterPackPopup.png, SpecialOffer_Popup.png |
| A2 | 🔴 | Daily Reward | Dải 7 ô ngày to rõ (ô đã nhận có dấu tick, ô hôm nay sáng + viền vàng, ngày 7 là rương lớn). Hiện các ô quá nhỏ, chữ không đọc được | DailyPopup.png |
| A3 | 🔴 | Battle Pass | Track 2 hàng Free/Premium dạng ô thưởng nối tiếp, ổ khoá, thanh XP dạng ống neon, banner mùa. Hiện chỉ là 3 dòng chữ | BattlePass_Popup.png |
| A4 | 🔴 | Gift popup | Rương quà mở nắp + tia sáng, khung nội dung thay ô vuông phẳng | GiftPopup.png |
| A5 | 🔴 | Nút REFRESH (chọn skill) | Nút cùng bộ với nút RESUME/REVIVE (bo tròn, bóng, icon xoay vòng) — hiện là ô xanh phẳng mặc định | g3.png |
| A6 | 🟡 | Victory / Defeat | Vẽ lại khung theo tông xanh neon (giữ ruy băng nhưng đổi panel xám đen → panel xanh đậm như Pause). Một bộ dùng chung, chỉ đổi màu ruy băng (vàng = thắng, tím/đỏ = thua) | victory.png, gameover.png |
| A7 | 🟡 | Campaign Map | Nền bản đồ có đường đi cong nối các hành tinh, node màn (đã qua có sao, đang mở phát sáng, khoá có ổ khoá), panel "STAGE xx / PLAY STAGE" cùng bộ khung neon. Hiện là cột dọc thẳng + nhiều khoảng trống | tabMap.png |
| A8 | 🟡 | Leaderboard | Bục podium top 1-2-3, khung dòng hạng, ảnh minh hoạ cho trạng thái Offline (thay dòng chữ cyan font mặc định) | tabLeaderboard.png |
| A9 | 🟡 | Gold Dungeon popup | Khung popup đúng chuẩn (tiêu đề đang dính sát viền), nút ENTER đặc màu vàng có icon vé | golddungeon.png |
| A10 | 🟡 | Bottom nav | Thêm chữ dưới icon (Shop / Upgrade / Home / Map / Rank) hoặc vẽ lại icon dễ hiểu hơn — icon bánh răng+mũi tên khó đoán là "Upgrade" | home.png |
| A11 | 🟡 | HUD trong trận | Thanh máu (HP) to rõ có icon trái tim/khiên đặt dưới đáy hoặc góc trên; nút Pause (icon ‖) thay icon bánh răng | g2.png |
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
| B12 | 🔴 | Starter Pack / Special Offer không có giá, không mua được tại chỗ, chỉ "Select a pack to view it in the Shop" → thêm 1 bước, giảm chuyển đổi | Nút giá mua trực tiếp trong popup (dùng `IapPurchaseService`); Special Offer cần đồng hồ đếm ngược + % giảm |
| B13 | 🔴 | Chữ tràn/đè khắp nơi: Skill Lab & Pilots nút "UNLOCK 3,000 COINS" 2 dòng bị bóp; Collection tên quái bị cắt ("DRONE FIGHTER", "HEAVY CRUISER"); Backpack "COINS 591" chạm viền, thanh "Select an item…" đè núm; Store chữ "SUPPLY CRATE" đè lên hình rương; Task "Destroy 50 enemies" sát icon coin | Bật auto-size TMP (đã có `TmpOverflow`) cho các label này; nới rộng nút |
| B14 | 🟡 | Pilots: mỗi pilot khoá có 2 nút "LOCKED" + "UNLOCK …" (trùng) | Bỏ nút LOCKED, chỉ giữ nút Unlock (mờ nếu không đủ tiền) |
| B15 | 🟡 | Nút mua không đủ tiền (Tech Crate 30 gem khi có 20, unlock skill 800…) chỉ xám, không giải thích | Bấm vào → toast "Thiếu X gem" + nút đi Shop |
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

## Thứ tự làm đề xuất
1. **B1–B4, B13** (Claude, chỉ code/layout, không cần art) — tác động lớn nhất tới cảm giác chơi.
2. **A5, A11 + B3, B7** (nút Refresh, HUD HP, nút pause).
3. **A1–A4 + B12** (nhóm popup bán hàng/phần thưởng — đang là placeholder rõ nhất, liên quan doanh thu).
4. **A6–A9** (Victory/Defeat, Map, Leaderboard, Gold Dungeon) rồi các mục ⚪.

## Chưa kiểm tra
LoadingScene, LootBox mở rương, Shop các tab Weapons/Items/Gems/Coins, popup LEVEL UP tài khoản, màn boss, Ads consent, kích thước màn khác (tablet, tai thỏ).
