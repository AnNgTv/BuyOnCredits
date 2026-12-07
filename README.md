# BuyOnCredits (Mua Nợ)

**BuyOnCredits** là mod Stardew Valley SMAPI bổ sung hệ thống mua hàng ghi nợ trong cửa hàng.

> Môi trường mục tiêu: Stardew Valley Android 1.6.15.2 với SMAPI Android 4.3.2.3. Các nền tảng/phiên bản khác chưa được xác minh.

## Tính năng
- Sổ nợ riêng theo file save, hạn trả mặc định 7 ngày.
- Lãi suất hằng ngày có thể cấu hình, chọn tính lãi trước hoặc sau hạn.
- Hỗ trợ tiền tệ cửa hàng vanilla dạng số: vàng, điểm lễ hội và Qi Gems.
- Theo dõi dư nợ, tiền đã trả, tiến trình, mốc thanh toán và nhắc hạn/quá hạn riêng theo từng loại tiền.
- Thanh toán ưu tiên lãi trước, sau đó đến gốc; khoản đến hạn sớm được xử lý trước.
- Nhấn **O** để mở sổ nợ.
- Nội dung trong game bằng tiếng Việt.

## Lệnh
- `/no xem` — xem sổ nợ.
- `/no tra <số lượng>` — trả nợ bằng vàng (cách viết rút gọn).
- `/no tra vang <số lượng>` — trả nợ bằng vàng.
- `/no tra lehoi <số lượng>` — trả nợ bằng điểm lễ hội.
- `/no tra casino <số lượng>` — trả nợ bằng xu sòng bạc.
- `/no tra qi <số lượng>` — trả nợ bằng Qi Gems.
- `/no trahet <loại tiền>` — trả hết khoản nợ thuộc loại tiền đã chọn, trong giới hạn số dư hiện có.
- `/no hotro` — hiển thị Discord hỗ trợ.

Tên loại tiền cũng có thể nhập bằng alias tiếng Anh hoặc ID: `gold/0`, `festival/1`, `qigems/4`.

**Giới hạn:** xu sòng bạc (currency ID 2), loại trao đổi vật phẩm/barter (currency ID 3), tiền tệ do mod khác thêm và cửa hàng tùy chỉnh chưa được hỗ trợ. Hỗ trợ từng cửa hàng cần được kiểm thử trong game.

## Cấu hình
- `DailyInterestPercent` — phần trăm lãi mỗi ngày.
- `DueDays` — số ngày đến hạn.
- `AllowCredit` — bật/tắt mua chịu.
- `ApplyInterestBeforeDueDate` — tính lãi trước hạn.
- `ApplyInterestAfterDueDate` — tính lãi sau hạn.
- `ShowDueReminders` — bật/tắt nhắc hạn.
- `OpenDebtKey` — phím mở sổ nợ (mặc định: O).

## Cài đặt
1. Tải ZIP trong mục Releases.
2. Giải nén thư mục mod vào thư mục `Mods` của SMAPI.
3. Khởi chạy game bằng SMAPI.

Nên sao lưu save và thử trên một bản save phụ trước khi dùng trong save chính. Bản build thành công không thay thế cho kiểm thử giao dịch thực tế trong game.

## Hỗ trợ
[BuyOnCredits Support Discord](https://discord.gg/5KvDH4UJcZ)

Có thể xem liên kết hỗ trợ trong game bằng lệnh `/no hotro`.

## Giấy phép
MIT. Xem [LICENSE](LICENSE).
