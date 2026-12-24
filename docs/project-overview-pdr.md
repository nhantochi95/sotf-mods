# Mục tiêu và quyết định

## Người dùng muốn gì
1. Các mod gom thành **một công cụ**: mở lên, cài, chơi. Sau này thêm hoặc sửa mod dễ dàng.
2. Noel: có **đồ trang trí thật** để anh và bạn bè cùng làm, cùng đặt, cùng thấy.
3. Nhà blueprint: hướng hiện tại đã ổn, làm tiếp.
4. TV: thành blueprint, bỏ nguyên liệu vào để xây, thay vì dán màn hình bằng phím.
5. Thêm item và công cụ thú vị giúp **xây tự động hơn**.
6. Việt hóa game.
7. Kế hoạch nằm trong repo local để AI khác đọc và làm theo.

## Quyết định đề xuất

| # | Quyết định | Lý do |
|---|---|---|
| Q1 | Launcher `SotfMods.exe` là công cụ duy nhất người chơi cần mở | Đã có sẵn cài, cập nhật, gỡ, tự quay lui. Không làm lại |
| Q2 | Mỗi mod vẫn là một DLL riêng, thêm một DLL chung `SotfCore` | Lỗi một mod không kéo sập mod khác; bật tắt và cập nhật từng cái được |
| Q3 | Trong game chỉ còn một phím mở bảng chung, mỗi mod là một mục | Hiện có năm phím rời nhau: F4, F6, F7, F10, F11 |
| Q4 | Đồ trang trí và TV vào **sách blueprint** của game, xây bằng nguyên liệu | Đúng cách chơi gốc; game lo phần bản vẽ, nguyên liệu, lưu và đồng bộ |
| Q5 | Nhà vẫn dùng khối thường của game | Gỡ mod nhà vẫn còn. Đã kiểm chứng, đừng đổi |
| Q6 | Điều khiển TV đi qua mạng của game, thay ntfy | Vào cùng phòng game là xem chung, không cần mã phòng, bớt một lỗ bảo mật |
| Q7 | Việt hóa là mod riêng, thay chữ lúc chạy | Không đụng file game, chỉ người cần mới cài, gỡ là hết |
| Q8 | Chuyển thành một repo ở giai đoạn 1, khi không phiên nào đang sửa | Tránh làm hỏng đường dẫn và việc của phiên khác |

Q1 và Q5 là hiện trạng. Các mục còn lại là đề xuất, coi là hướng mặc định cho tới khi người dùng đổi.

## Đánh đổi cần biết
- Đồ trang trí và TV dạng blueprint cần **mọi người chơi cài cùng bản mod**. Gỡ mod rồi mở và lưu save thì đồ trang trí (cả xây xong lẫn bản vẽ dở) mất hẳn, cài lại không tự hồi (đã thử 24/12/2026).
- Bộ mod không khí (tuyết, nhạc) vẫn chỉ ở máy từng người.
- RedLoader không có bản mới từ 02/2025. Có báo lỗi mở là không khởi động được sau bản vá Windows tháng 7/2026. Bộ mod phụ thuộc vào nó và chưa có đường lui.

## Không làm
- Máy chủ riêng, tài khoản, chợ mod.
- Menu gian lận. Đã có nhiều mod làm sẵn.
- Dịch chữ in trên hình ảnh (giấy tờ trong truyện) ở đợt đầu.
