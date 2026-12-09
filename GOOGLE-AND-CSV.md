# Nhập / Xuất và Google Login

Quản trị viên và giảng viên mở **Nhập / Xuất dữ liệu** trên thanh bên.
CSV UTF-8 (mở bằng Excel), tối đa 1 MB / 5.000 dòng, dấu phân cách phẩy.
Tải file mẫu để lấy đúng tên và thứ tự cột; trang hiển thị DepartmentId của các khoa.
Sinh viên / giảng viên chỉ thêm mới; email hoặc mã trùng sẽ hủy toàn bộ lượt nhập.
Tài khoản nhập mới không có mật khẩu mặc định: dùng Google với email thực tế đã nhập.
Để cập nhật điểm, xuất CSV bảng điểm, sửa Grade (0–10, dấu chấm; trống để xóa), rồi nhập lại.
Giữ nguyên EnrollmentId, StudentId, CourseCode, SemesterId. Giảng viên chỉ có quyền với môn phụ trách.

## Cấu hình Google

Tạo OAuth Client loại Web application trong Google Cloud Console.
Thêm Authorized redirect URI là `https://<host>:<port>/signin-google` theo URL chạy thực tế.
Profile HTTPS của dự án dùng `https://localhost:7100/signin-google`; chạy với `--launch-profile https`.
Cấu hình biến môi trường trước khi chạy (không lưu secret vào mã nguồn):

```powershell
$env:Authentication__Google__ClientId = '<client-id>'
$env:Authentication__Google__ClientSecret = '<client-secret>'
dotnet run --project SIMS.Web
```

Nhấn **Đăng nhập bằng Google** trên thanh điều hướng. Email Google phải được Google xác minh,
khớp tài khoản SIMS đang hoạt động. Vai trò được giữ từ SIMS; Google không tự tạo tài khoản mới.
Nếu có 2FA, hệ thống vẫn yêu cầu bước xác thực thứ hai. Thiếu cấu hình OAuth thì ứng dụng vẫn chạy,
nhưng nút Google báo chưa cấu hình. Chưa thể kiểm thử OAuth thực tế nếu chưa có client credentials.

Tài liệu tham khảo: https://learn.microsoft.com/aspnet/core/security/authentication/social/google-logins
