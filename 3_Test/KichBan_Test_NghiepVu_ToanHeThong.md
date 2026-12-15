# Kịch Bản Kiểm Thử Nghiệp Vụ Toàn Hệ Thống CEMS & Đánh Giá Trải Nghiệm Người Dùng

> **Mục tiêu tài liệu:**
> 1. Kiểm thử toàn diện tất cả luồng nghiệp vụ (luồng chuẩn, kiểm tra ràng buộc, phân quyền chéo, tự động hóa quá hạn và đồng bộ thời gian thực SignalR).
> 2. Đánh giá hệ thống dưới góc nhìn **người dùng thực tế** (Admin, Kỹ thuật viên, Giảng viên) để chỉ ra những điểm bất tiện, thiếu sót hoặc mâu thuẫn nghiệp vụ còn tồn tại.

---

## I. Chuẩn Bị Trước Khi Test

| Hạng mục | Thông tin chuẩn bị |
| :--- | :--- |
| **Tài khoản Admin** | `admin@cems.com` / `Admin@123` |
| **Tài khoản Kỹ thuật viên (Tech 1)** | `tech@cems.com` / `Tech@123` *(Nên tạo thêm 1 Tech 2 `@gmail.com` ở Luồng 3 để test phân quyền chéo giữa 2 KTV)* |
| **Tài khoản Giảng viên** | `lecturer@cems.com` / `Lecturer@123` |
| **Cách mở trình duyệt** | Mở **3 cửa sổ trình duyệt riêng biệt** (VD: Chrome thường cho Admin, Chrome Ẩn danh cho Technician, Edge cho Lecturer) để test phân quyền và thấy rõ hiệu ứng **SignalR tự cập nhật không cần F5**. |

---

## II. Kịch Bản Test Chi Tiết Theo Từng Luồng Nghiệp Vụ

### Luồng 1: Đăng nhập, Khóa tạm thời & Quên mật khẩu (`Auth`)

| Mã TC | Vai trò | Tình huống kiểm thử | Các bước thực hiện | Kết quả mong đợi |
| :--- | :--- | :--- | :--- | :--- |
| **TC-01** | Tất cả | Đăng nhập thành công đúng vai trò | Nhập `admin@cems.com` / `Admin@123` → Bấm **Đăng nhập** | Vào trang Dashboard của Admin, hiển thị đúng tên và vai trò trên góc phải. |
| **TC-02** | Khách | Đăng nhập với email không tồn tại | Nhập `khongtontai@gmail.com` / `Admin@123` | Báo lỗi *"Tài khoản không tồn tại hoặc đã bị khóa"*. |
| **TC-03** | Khách | Nhập sai mật khẩu liên tiếp 5 lần (Brute-force lockout) | Với tài khoản phụ (VD Tech 2), cố tình nhập sai mật khẩu 5 lần liên tiếp | Lần 1–4 báo số lần thử còn lại; lần thứ 5 báo **khóa tài khoản tạm thời 15 phút**. Thử nhập đúng mật khẩu ngay sau đó vẫn bị chặn đăng nhập. |
| **TC-04** | Khách | Quên mật khẩu & giới hạn chống spam (tối đa 3 lần/24h) | Bấm **Quên mật khẩu?** → Nhập email hợp lệ → Gửi liên tiếp 4 lần | 3 lần đầu gửi thành công (nhận link qua Gmail nếu đã cấu hình SMTP); lần thứ 4 bị chặn với thông báo vượt quá số lần cho phép trong 24 giờ. |
| **TC-05** | Khách | Đặt lại mật khẩu và tự mở khóa tạm thời | Mở link khôi phục trong vòng 15 phút → Đặt mật khẩu mới đúng chuẩn (≥8 ký tự, chữ hoa, thường, số, ký tự đặc biệt, không dấu cách) | Đổi mật khẩu thành công, bộ đếm đăng nhập sai reset về 0, đăng nhập ngay được bằng mật khẩu mới; bấm lại link cũ báo token đã sử dụng. |
| **TC-06** | Đã đăng nhập | Đăng xuất & chặn quay lại bằng nút Back | Bấm avatar góc phải → **Đăng xuất** → Gõ trực tiếp URL `/User` hoặc `/Equipments` | Bị chuyển hướng ngay về `/Auth/Login`. |

---

### Luồng 2: Hồ sơ cá nhân & Đổi mật khẩu (`Profile`)

| Mã TC | Vai trò | Tình huống kiểm thử | Các bước thực hiện | Kết quả mong đợi |
| :--- | :--- | :--- | :--- | :--- |
| **TC-07** | Bất kỳ | Cập nhật Họ tên & Số điện thoại hợp lệ | Vào **Hồ sơ cá nhân** → Nhập họ tên có nhiều khoảng trắng thừa và SĐT 10 số bắt đầu bằng `0` → Lưu | Hệ thống tự chuẩn hóa khoảng trắng họ tên, lưu SĐT thành công; Mã nhân sự, Email, Vai trò không bị thay đổi. |
| **TC-08** | Bất kỳ | Kiểm tra ràng buộc SĐT & Ảnh đại diện | Nhập SĐT `12345` hoặc tải file `.pdf` / ảnh `> 2MB` | Báo lỗi rõ ràng định dạng SĐT (10 số bắt đầu bằng 0), định dạng ảnh (`.jpg/.jpeg/.png`) hoặc dung lượng tối đa 2MB. |
| **TC-09** | Bất kỳ | Đổi mật khẩu trùng mật khẩu cũ hoặc sai mật khẩu hiện tại | Vào **Đổi mật khẩu** → Nhập sai mật khẩu cũ; sau đó nhập mật khẩu mới giống hệt mật khẩu cũ | Cả 2 trường hợp đều bị chặn kèm thông báo lỗi tương ứng. |
| **TC-10** | Bất kỳ | Đổi mật khẩu thành công | Nhập đúng mật khẩu cũ + mật khẩu mới hợp lệ → Xác nhận | Hệ thống lưu mật khẩu mới, **tự động đăng xuất** và yêu cầu đăng nhập lại bằng mật khẩu mới. |

---

### Luồng 3: Quản lý Tài khoản & Gán phòng cho Giảng viên (`Admin - User`)

| Mã TC | Vai trò | Tình huống kiểm thử | Các bước thực hiện | Kết quả mong đợi |
| :--- | :--- | :--- | :--- | :--- |
| **TC-11** | Admin | Kiểm tra quy tắc Mã người dùng theo Vai trò | Tạo tài khoản chọn vai trò `Technician` nhưng nhập mã `LEC05`, hoặc chọn `Lecturer` nhưng nhập `TECH05` | Bị chặn: Admin bắt buộc `ADM...`, Technician bắt buộc `TECH...`, Lecturer bắt buộc `LEC...` kèm số. |
| **TC-12** | Admin | Kiểm tra ràng buộc đuôi Email `@gmail.com` | Tạo tài khoản mới với email `test@yahoo.com` hoặc `test@cems.com` | Bị chặn với thông báo *"Email bắt buộc phải có đuôi là @gmail.com"*. |
| **TC-13** | Admin | Tạo mới Kỹ thuật viên & Giảng viên (có gán phòng) | 1) Tạo `TECH02` với Gmail thật.<br>2) Tạo `LEC02`, chọn gán phòng `AL101`, `BE301` → Lưu | Tạo thành công với mật khẩu mặc định `Cems@123` (gửi mail thông báo nếu đã điền App Password). Đăng nhập `LEC02` thấy đúng 2 phòng `AL101`, `BE301`. |
| **TC-14** | Admin | Chặn tự khóa hoặc tự hạ quyền chính mình | Admin thử sửa vai trò của chính mình sang `Lecturer` hoặc gọi khóa tài khoản của chính mình | Hệ thống từ chối, trên bảng danh sách nút khóa của dòng Admin bị vô hiệu hóa. |
| **TC-15** | Admin | Khóa tài khoản người dùng (`IsActive = false`) | Bấm nút **Khóa** ở dòng `TECH02` → Mở trình duyệt khác đăng nhập `TECH02` | Tài khoản chuyển sang `Đã khóa`, đăng nhập bị từ chối ngay tại màn hình Login. |

---

### Luồng 4: Quản lý Phòng học & Nhật ký phòng (`Admin - Room`)

| Mã TC | Vai trò | Tình huống kiểm thử | Các bước thực hiện | Kết quả mong đợi |
| :--- | :--- | :--- | :--- | :--- |
| **TC-16** | Admin | Kiểm tra quy tắc tiền tố Mã phòng theo Tòa nhà | Tạo phòng mới: chọn tòa `Alpha` nhưng nhập mã `BE105` | Bị chặn: Tòa `Alpha` phải bắt đầu bằng `AL`, `Beta` → `BE`, `Delta` → `DE`, `Gamma` → `GA`. |
| **TC-17** | Admin | Kiểm tra giới hạn sức chứa theo Loại phòng | Chọn `Phòng học (P)` hoặc `Phòng LAB` nhập sức chứa `50` (>35); hoặc `Phòng hội trường` nhập `120` (>100) | Bị chặn theo quy tắc sức chứa tối đa của từng loại phòng. |
| **TC-18** | Admin | Tạo phòng mới hợp lệ & kiểm tra log | Tạo phòng `AL105` (Alpha, Phòng học, sức chứa 30) → Mở **Lịch sử hoạt động phòng** | Phòng tạo thành công ở trạng thái Hoạt động, tự động ghi 1 dòng vào `RoomStatusLogs` (*"Thêm phòng mới"*). |
| **TC-19** | Admin | Chặn khóa phòng khi bên trong vẫn còn thiết bị | Bấm **Tạm ngưng/Khóa** phòng `AL101` (đang có máy chiếu, loa, micro) | Bị chặn với thông báo *"Không thể khóa phòng học này vì vẫn còn thiết bị bên trong"*. |
| **TC-20** | Admin | Khóa & Mở khóa phòng trống | Bấm khóa phòng `AL105` (chưa có thiết bị) → Kiểm tra bên Giảng viên & dropdown tạo thiết bị | Phòng chuyển sang Tạm ngưng, biến mất khỏi danh sách phòng hoạt động và được ghi nhận vào nhật ký trạng thái phòng. |

---

### Luồng 5: Quản lý Danh mục Thiết bị (`Admin - EquipmentCategory`)

| Mã TC | Vai trò | Tình huống kiểm thử | Các bước thực hiện | Kết quả mong đợi |
| :--- | :--- | :--- | :--- | :--- |
| **TC-21** | Admin | Thêm danh mục mới & chặn trùng tên | Thêm danh mục `"Điều hòa"` → Thử thêm tiếp `"Điều hòa"` lần 2 | Lần 1 thành công; lần 2 báo lỗi *"Tên danh mục này đã tồn tại"*. |
| **TC-22** | Admin | Chặn xóa danh mục đang có thiết bị | Bấm **Xóa** ở danh mục `"Máy chiếu"` (đang có thiết bị gắn vào) | Bị chặn với thông báo *"Không thể xóa danh mục này vì đang có thiết bị thuộc về nó"*. |
| **TC-23** | Admin | Xóa danh mục rỗng | Bấm **Xóa** ở danh mục `"Điều hòa"` (0 thiết bị) | Xóa thành công khỏi danh sách. |

---

### Luồng 6: Quản lý Kho Thiết bị (`Admin & Technician - Equipments`)

| Mã TC | Vai trò | Tình huống kiểm thử | Các bước thực hiện | Kết quả mong đợi |
| :--- | :--- | :--- | :--- | :--- |
| **TC-24** | Admin | Thêm thiết bị mới lưu kho vs bàn giao ngay vào phòng | 1) Thêm `EQ-KHO-01` (để trống phòng).<br>2) Thêm `EQ-AL105-PRJ-01` (chọn phòng `AL105`). | Cả 2 có trạng thái mặc định `Đang sử dụng (InUse)`. Thiết bị 2 tự động có thêm 1 bản ghi trong tab **Lịch sử luân chuyển phòng**. |
| **TC-25** | Admin | Kiểm tra trang Chỉnh sửa thiết bị (đã khóa định danh & trạng thái) | Mở **Chỉnh sửa** thiết bị `EQ-LAB301-PRJ-001` | 3 ô `Mã tài sản`, `Loại thiết bị`, `Trạng thái hiện tại` đều bị làm mờ khóa chặt; không còn các ô thừa (Nhà cung cấp, Ngày mua, Bảo hành). Sửa Tên/Hãng/Serial/Ghi chú → Lưu thành công và ghi vết vào tab **Nhật ký chỉnh sửa**. |
| **TC-26** | Admin | Thử can thiệp F12 gửi `Status` giả khi Edit | Dùng DevTools thêm `<input name="Status" value="InUse">` vào form Edit của thiết bị đang `Chờ sửa chữa` → Lưu | Backend bỏ qua giá trị giả, trạng thái thiết bị trong DB vẫn giữ nguyên `PendingRepair`. |
| **TC-27** | Technician | Kiểm tra phân quyền Thêm / Sửa thiết bị với KTV | Đăng nhập `Technician` → Mở Kho Thiết bị → Thử gõ URL `/Equipments/Create` hoặc `/Equipments/Edit/1` | Không thấy nút Thêm/Sửa trên bảng; gõ URL trực tiếp bị chặn chuyển sang `AccessDenied`. |

---

### Luồng 7: Giảng viên Xem phòng & Báo cáo sự cố (`Lecturer`)

| Mã TC | Vai trò | Tình huống kiểm thử | Các bước thực hiện | Kết quả mong đợi |
| :--- | :--- | :--- | :--- | :--- |
| **TC-28** | Lecturer | Chỉ xem được phòng đã được Admin phân công | Đăng nhập `lecturer@cems.com` (chắc chắn Admin đã gán phòng `AL101` cho GV này) → Vào **Phòng của tôi** → Thử sửa URL `?roomId=999` (phòng không được gán) | Chỉ liệt kê đúng các phòng được gán; cố tình truyền `roomId` phòng khác bị báo lỗi từ chối. |
| **TC-29** | Lecturer | Báo hỏng thiết bị đang hoạt động (`InUse`) | Chọn phòng `AL101` → Bấm **Báo hỏng** ở thiết bị `EQ-P101-PRJ-001` → Nhập mô tả lỗi → Gửi | 1) Tạo phiếu sự cố `Pending` (chưa gán KTV).<br>2) Trạng thái thiết bị tự động nhảy từ `InUse` sang `PendingRepair` (`Chờ sửa chữa`).<br>3) Cửa sổ trình duyệt của **Admin** tự động nhảy chuông thông báo mới qua **SignalR** mà không cần F5. |
| **TC-30** | Lecturer | Chặn báo hỏng trùng trên cùng 1 thiết bị đang chờ sửa | Thử bấm hoặc gõ URL báo hỏng lại cho chính thiết bị `EQ-P101-PRJ-001` vừa báo | Hệ thống chặn, báo thiết bị đang có sự cố chờ xử lý / không ở trạng thái hoạt động bình thường. |
| **TC-31** | Lecturer | Sửa hoặc Hoàn tác (Hủy) báo cáo trong vòng 5 phút đầu | Ngay sau khi báo hỏng (< 5 phút và chưa có KTV nhận), vào chi tiết báo cáo → Sửa mô tả → Sau đó bấm **Hoàn tác/Hủy** | Sửa thành công; khi Hủy thì sự cố chuyển sang `Cancelled` và **thiết bị tự động khôi phục về `InUse`**. *(Nếu để quá 5 phút hoặc KTV đã nhận sang `InProgress` thì hệ thống chặn sửa/hủy).* |

---

### Luồng 8: Điều phối Sự cố, Quản lý Kỹ thuật viên & Xử lý Quá hạn (`Admin & Technician`)

| Mã TC | Vai trò | Tình huống kiểm thử | Các bước thực hiện | Kết quả mong đợi |
| :--- | :--- | :--- | :--- | :--- |
| **TC-32** | Admin | Kiểm tra liên kết từ trang **Quản lý Kỹ thuật viên** sang **Sự cố & Bảo trì** | Khi có sự cố mới chưa giao, Admin mở **Quản lý Kỹ thuật viên** | Hiện thanh nhắc *"Hiện đang có X sự cố chờ phân công — đang có Y KTV rảnh"* kèm nút **Phân công tại Sự cố & Bảo trì**; bấm vào chuyển thẳng sang danh sách sự cố lọc sẵn `Pending`. |
| **TC-33** | Admin | Phân công sự cố kèm thời hạn tiếp nhận (Test quá hạn 1 phút) | Admin vào sự cố mới → Chọn `Tech 1` + Thời hạn **`1 phút (Test / Demo)`** → Bấm **Phân công** | 1) Nút ở bảng của Admin đổi từ `Phân công` thành `Chi tiết`, nhãn trạng thái hiện `Chờ KTV nhận` kèm giờ hạn.<br>2) Sang trang **Quản lý Kỹ thuật viên**, `Tech 1` tự chuyển sang màu vàng **`Chờ tiếp nhận`**.<br>3) Cửa sổ của `Tech 1` tự động hiện sự cố mới + chuông thông báo qua SignalR. |
| **TC-34** | Hệ thống | **Tự động thu hồi sự cố khi KTV quá hạn không nhận (Plan A)** | Sau TC-33, **không** bấm Tiếp nhận bên `Tech 1`, đợi qua **1 phút** → Bấm làm mới hoặc mở trang bên Admin / Tech | 1) Sự cố tự động được thu hồi (`AssignedTo = null`, gắn nhãn đỏ **`Quá hạn thu hồi`**).<br>2) Trạng thái `Tech 1` tự quay về xanh **`Đang rảnh`**.<br>3) Nút bên Admin tự quay lại thành **`Phân công`**.<br>4) Cả Admin và `Tech 1` đều nhận thông báo thu hồi do quá hạn. |
| **TC-35** | Admin | Thu hồi phân công thủ công bằng Modal xác nhận | Admin giao lại sự cố (chọn hạn 30 phút) → Bấm **Thu hồi phân công ngay** (hoặc nút **Thu hồi** ở Quản lý KTV) | Hiện **Bootstrap Modal** xác nhận lịch sự; bấm **Xác nhận thu hồi** thì sự cố quay ngay về `Chờ phân công`, `Tech 1` nhận thông báo. |
| **TC-36** | Admin & Tech 2 | **Kiểm tra chặn phân quyền chéo (`Accept` / `Resolve`)** | Admin giao sự cố #X cho `Tech 1` → `Tech 1` bấm **Tiếp nhận** (`InProgress`).<br>1) **Admin** mở trang sự cố #X.<br>2) **Tech 2** gõ thẳng URL `/TechnicianIncidents/Details/X` hoặc cố POST vào `Accept`/`Resolve`. | 1) **Admin** chỉ thấy nút `Chi tiết` và khung chỉ xem *"KTV Tech 1 đang xử lý"*, hoàn toàn **không có** nút `Xử lý` hay form `Resolve` (gửi POST cũng bị chặn 403).<br>2) **Tech 2** bị chặn ngay từ cửa kèm thông báo không có quyền truy cập sự cố của người khác. |
| **TC-37** | Tech 1 | KTV được giao Tiếp nhận & Hoàn thành sửa chữa (`Resolve`) | `Tech 1` bấm **Tiếp nhận** → Nhập mô tả kết quả sửa chữa → Bấm **Hoàn thành sửa chữa** | 1) Sự cố chuyển sang `Đã giải quyết (Resolved)`.<br>2) Trạng thái thiết bị tự động khôi phục từ `PendingRepair` về **`InUse`** (ghi log đầy đủ).<br>3) Trạng thái `Tech 1` ở trang Quản lý KTV tự về **`Đang rảnh`**, số sự cố hoàn thành `+1`.<br>4) Giảng viên báo hỏng và Admin đều nhận thông báo hoàn thành ngay lập tức. |
| **TC-38** | Admin | Gom nhóm sự cố cùng phòng trong 5 phút (`GroupedIncidents`) | Giảng viên báo hỏng liên tiếp 2 thiết bị cùng phòng `AL101` trong vòng < 5 phút → Admin mở `/TechnicianIncidents/GroupedIncidents` → Chọn KTV phân công nhóm | Hệ thống gom 2 sự cố vào cùng 1 nhóm phòng và phân công xoay vòng kèm hạn tiếp nhận mặc định 30 phút. |

---

### Luồng 9: Luân chuyển Thiết bị giữa các phòng / kho (`Technician & Admin`)

| Mã TC | Vai trò | Tình huống kiểm thử | Các bước thực hiện | Kết quả mong đợi |
| :--- | :--- | :--- | :--- | :--- |
| **TC-39** | Technician | Đề xuất luân chuyển thiết bị sang phòng khác | Đăng nhập `Technician` → Vào menu **Luân chuyển** → Chọn 1 thiết bị ở `AL101` → Đề xuất chuyển sang `BE301` (nhập lý do) | Tạo yêu cầu `Pending`; nếu chọn phòng đích trùng phòng hiện tại hệ thống chặn báo lỗi; Admin nhận thông báo đề xuất mới ngay lập tức. |
| **TC-40** | Admin | Từ chối yêu cầu luân chuyển | Admin vào **Yêu cầu Luân chuyển** → Bấm **Từ chối** + ghi chú lý do | Yêu cầu chuyển sang `Rejected`, vị trí thiết bị **giữ nguyên ở phòng cũ**, KTV nhận thông báo bị từ chối. |
| **TC-41** | Admin | Phê duyệt yêu cầu luân chuyển | KTV gửi đề xuất mới → Admin bấm **Duyệt** | Yêu cầu chuyển sang `Approved`, `CurrentRoomId` của thiết bị đổi sang phòng mới, ghi thêm 1 dòng vào **Lịch sử luân chuyển phòng**, KTV nhận thông báo được duyệt. |

---

### Luồng 10: Đề xuất & Phê duyệt Thanh lý Thiết bị (`Technician & Admin`)

| Mã TC | Vai trò | Tình huống kiểm thử | Các bước thực hiện | Kết quả mong đợi |
| :--- | :--- | :--- | :--- | :--- |
| **TC-42** | Technician | KTV gửi đề xuất thanh lý thiết bị hỏng nặng | KTV vào Kho Thiết bị → Bấm icon thùng rác (**Đề xuất thanh lý**) → Nhập lý do → Gửi | Tạo `DisposalRequest` trạng thái `Pending`; trạng thái thiết bị tự động chuyển sang **`ProposedDisposal` (`Đề xuất thanh lý`)**; Admin nhận thông báo. |
| **TC-43** | Admin | Admin từ chối đề xuất thanh lý | Admin vào **Yêu cầu Thanh lý** → Bấm **Từ chối** | Yêu cầu chuyển sang `Rejected`; trạng thái thiết bị tự động khôi phục về **`InUse`**; ghi log lịch sử thiết bị. |
| **TC-44** | Admin | Admin duyệt thanh lý (hoặc Admin thanh lý trực tiếp) | Admin duyệt yêu cầu thanh lý (hoặc tự bấm Thanh lý từ Kho Thiết bị) | Trạng thái thiết bị chuyển hẳn sang **`Disposed` (`Đã thanh lý`)**; các sự cố đang mở của thiết bị đó (nếu có) tự động được đóng lại; các nút Sửa / Thanh lý / Luân chuyển trên thiết bị đã thanh lý tự ẩn hoàn toàn. |

---

## III. Đánh Giá Thực Tế Dưới Góc Nhìn Người Dùng: Những Điểm Bất Lợi, Lỗ Hổng & Thiếu Sót Còn Tồn Tại

Sau khi rà soát toàn bộ code và đặt mình vào vị trí 3 người dùng thực tế (**Admin, Kỹ thuật viên, Giảng viên**), dưới đây là những điểm **bất lợi / lỗi nhỏ / thiếu sót nghiệp vụ thực sự đang tồn tại trong code hiện tại** (xếp theo mức độ ưu tiên từ cao xuống thấp để bạn cân nhắc sửa trước khi bảo vệ):

| STT | Mức độ | Điểm bất lợi / Lỗ hổng phát hiện | Vị trí trong code | Ảnh hưởng tới người dùng & Gợi ý xử lý đơn giản |
| :--- | :--- | :--- | :--- | :--- |
| **1** | 🔴 **Lỗi thật (Nên sửa ngay)** | **KTV bấm vào thông báo chuông "Luân chuyển được duyệt/từ chối" bị văng sang trang `AccessDenied`** | `NotificationsController.cs` (dòng 57–58) | Khi bấm thông báo `TransferRequest`, hệ thống đang chuyển hướng mọi người dùng tới `/Equipments/TransferRequests` (trang chỉ dành cho `Admin`). Nếu là `Technician` thì phải chuyển về `/Equipments/Transfers`. *(Sửa chỉ 3 dòng `if`)* |
| **2** | 🔴 **Lỗi thật (Nên sửa ngay)** | **Trang Sửa tài khoản (`User/Edit`) cho sửa ô Email nhưng bấm Lưu xong... không lưu Email vào Database** | `UserController.cs` (dòng 315–318) | Form cho nhập Email mới nhưng hàm `POST Edit` chỉ gán `UserCode` và `Role`, bỏ quên `user.Email = model.Email` (và cũng chưa check trùng Email với người khác). Ngoài ra 3 tài khoản mẫu đang dùng đuôi `@cems.com`, nếu Admin vào sửa gán phòng cho `lecturer@cems.com` sẽ bị vướng lỗi bắt đuôi `@gmail.com`. |
| **3** | 🟠 **Bất tiện lớn cho Giảng viên** | **Menu của Giảng viên thiếu mục "Lịch sử báo hỏng của tôi"** | `_Layout.cshtml` (dòng 103–112) & `LecturerRoomsController.cs` | Code đã làm sẵn trang `/IncidentReports` (xem toàn bộ sự cố đã báo + trạng thái sửa chữa), nhưng trên thanh menu bên trái của Giảng viên **quên chưa gắn link**! Hơn nữa ở trang *Phòng của tôi*, khi KTV bấm nhận việc (`InProgress`), nút xem tiến độ sự cố cũng biến mất khiến Giảng viên không biết theo dõi ở đâu. *(Chỉ cần thêm 1 dòng menu cho Lecturer là giải quyết gọn)* |
| **4** | 🟠 **Lỗ hổng nghiệp vụ** | **Admin khóa tài khoản KTV (`IsActive = false`) khi KTV đó đang giữ sự cố `Pending` / `InProgress`** | `UserController.cs` (`ToggleStatus`, dòng 356) | Nếu KTV đang sửa dở hoặc đang chờ nhận sự cố mà bị Admin khóa tài khoản, sự cố vẫn dính với KTV bị khóa dẫn đến bị "treo". *Gợi ý:* Chặn không cho khóa KTV khi họ đang có sự cố `InProgress` (giống như chặn khóa phòng còn thiết bị), và tự động thu hồi các sự cố `Pending`. |
| **5** | 🟠 **Lỗ hổng nghiệp vụ** | **Vẫn đề xuất luân chuyển được thiết bị đang bị hỏng (`PendingRepair`) hoặc tạo trùng nhiều đơn luân chuyển** | `EquipmentsController.cs` (`Transfers` / `ProposeTransfer`) | Thiết bị đang hỏng chờ KTV tới phòng A sửa mà lại bị đề xuất chuyển sang phòng B sẽ gây loạn vị trí; hoặc 1 thiết bị bị bấm gửi 2–3 đơn luân chuyển `Pending` cùng lúc. *Gợi ý:* Chỉ cho đề xuất luân chuyển khi thiết bị `Status == "InUse"` và chưa có đơn luân chuyển `Pending` nào. |
| **6** | 🟡 **Bất tiện nhỏ về giao diện** | **Upload ảnh đại diện xong nhưng góc trên bên phải vẫn hiện avatar chữ cái mặc định** | `_Layout.cshtml` (dòng 119) | Trang *Hồ sơ cá nhân* đã có chức năng upload ảnh avatar rất xịn, nhưng thanh Topbar lại gắn cứng ảnh `ui-avatars.com` theo tên chứ không lấy ảnh người dùng đã upload. |
| **7** | 🟡 **Lệch số liệu nhỏ** | **Không khóa được phòng học nếu trong phòng có thiết bị "Đã thanh lý (`Disposed`)"** | `RoomController.cs` (dòng 200) | Khi thiết bị được duyệt thanh lý (`Disposed`), `CurrentRoomId` vẫn giữ ID phòng cũ nên khi kiểm tra `AnyAsync(e => e.CurrentRoomId == id)` phòng vẫn bị tính là còn thiết bị. Khi thanh lý xong nên gán luôn `CurrentRoomId = null` (đưa ra khỏi phòng). |
| **8** | 🟡 **Dư thừa trên Dashboard** | **Thẻ "Đang bảo trì ngoài" trên Dashboard Admin luôn bằng `0` & nút Gom nhóm sự cố bị ẩn** | `HomeController.cs` (dòng 47) | Database có bảng `MaintenanceTickets` (bảo trì ngoài) nhưng dự án chỉ làm luồng sửa tại chỗ nên số liệu `UnderMaintenance` luôn = `0` (cô giáo nhìn Dashboard dễ hỏi *"Sao mục Bảo trì ngoài này làm như nào để tăng lên?"*). Nên đổi thẻ đó thành **"Chờ sửa chữa (`PendingRepair`)"** hoặc **"Tổng Kỹ thuật viên rảnh"** sẽ thực tế và khớp 100% với tính năng đang có! |
| **9** | 🟢 **Tính năng nhỏ nếu muốn cộng điểm** | **Chuông thông báo chưa có nút "Đánh dấu đã đọc tất cả"** & **Báo hỏng chưa đính kèm ảnh** | `Notification/Default.cshtml` | Khi test nhiều lần chuông lên 15–20 thông báo phải bấm đọc từng cái một khá mỏi tay; thêm 1 nút nhỏ *"Đọc tất cả"* ở góc hộp chuông làm rất nhanh (10 dòng code) mà trải nghiệm dùng sướng hơn hẳn. |
