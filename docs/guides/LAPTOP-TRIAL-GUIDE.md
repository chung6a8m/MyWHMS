# Chạy thử MyWHMS trên laptop Windows

## Lần đầu

Mở PowerShell 7.4 trở lên tại thư mục repository. Cài Git, .NET SDK 10.0.405 và cả hai runtime `Microsoft.NETCore.App` / `Microsoft.AspNetCore.App` 10.0.16, Node 24.23.0 với npm 11.21.3, SQL Server Express LocalDB và `sqlcmd`. Repo quyết định các phiên bản khi cập nhật. Nếu có bộ Node riêng, truyền `-NodeDirectory <thư-mục-có-node.exe-và-npm.cmd>` cho Initialize. Cần ít nhất 2 GiB trống để bắt đầu build và thêm dung lượng cho các phiên bản, database và backup.

```powershell
.\scripts\dev\Initialize-Dev.ps1
.\scripts\dev\Seed-Demo.ps1 -Profile ReadyToOperate
.\scripts\dev\Start-Dev.ps1
```

Seed hỏi tài khoản quản trị của database thử nghiệm. Tài khoản mới là `admin`, với mật khẩu bootstrap Serene là tên framework viết thường. Dùng tài khoản bootstrap chỉ trên loopback. Sau khi đăng nhập lần đầu, đổi mật khẩu qua menu tài khoản và cập nhật email để có thể sử dụng chức năng khôi phục mật khẩu của ứng dụng. Thêm `-CreateScopedUsers` khi seed lần đầu nếu muốn nhập mật khẩu riêng cho hai tài khoản kho mẫu.

Seed cấp **All Warehouses** cho tài khoản quản trị đã đăng nhập nếu chưa có quyền phạm vi này. Nếu bỏ qua seed, vào **Administration → Warehouse Scope Grants** để gán phạm vi trước khi tạo kho đầu tiên.

`ReadyToOperate` tạo danh mục tiếng Việt cho 3 kho, 5 nhóm sản phẩm, 25 sản phẩm, 5 đơn vị tính, 15 quy đổi, 5 nhà cung cấp và 15 khách hàng thuộc 3 nhóm. Nước suối mẫu có hai lần nhập 100 và 50 chai theo giá gốc 10.000 VND/chai. Một đơn bán đặt 60 chai và đã giao 40. Một phiếu chuyển 30 chai đang trên đường. Một đơn bán còn ở Draft. `MasterDataOnly` bỏ bước lập chứng từ. Chỉ chạy `GoldenScenario` trên một workspace mới dành riêng cho bài kiểm tra, dùng `-Instance` riêng và các số đối chiếu trong [Golden Business Scenario](../acceptance/GOLDEN_BUSINESS_SCENARIO.md).

## Hằng ngày

```powershell
.\scripts\dev\Start-Dev.ps1
.\scripts\dev\Get-DevStatus.ps1
.\scripts\dev\Stop-Dev.ps1
```

Dùng `-NoBrowser` để mở địa chỉ được in thủ công. Bấm **Save draft** trên chứng từ trước khi Stop. Sau khi khởi động lại, mở bản ghi đã lưu theo số chứng từ để tiếp tục. Trình duyệt có thể yêu cầu đăng nhập lại.

### Vòng lặp sửa mã

Dùng bộ Node/npm và .NET đã pin để chạy `dotnet restore MyWHMS.slnx --locked-mode`, rồi `dotnet build MyWHMS.slnx --no-restore` trong checkout phát triển. Build kiểm tra lại cây npm, mã do Sergen tạo và tệp frontend trước khi tái sử dụng. Có thể chạy `dotnet run --project src/MyWHMS.Web --no-build` với cấu hình và database phát triển riêng. Các lệnh này ghi vào checkout phát triển. `Start-Dev.ps1` khởi động bản phát hành đã xác minh trong workspace dùng thử. Để đưa mã nguồn đã commit vào workspace dùng thử, dùng quy trình cập nhật bên dưới.

## Thực hành nghiệp vụ

Tên menu dưới đây theo giao diện tiếng Anh. Có thể chuyển ngôn ngữ trong menu tài khoản.

| Mở từ menu | Thao tác và kết quả |
|---|---|
| **MasterData → Warehouse, Product, Unit Measure, Product Unit Conversion** | Mở nước suối, kiểm tra đơn vị cơ sở Chai và quy đổi Thùng. Thêm hoặc sửa một danh mục thử nghiệm rồi mở lại để xem thay đổi. |
| **Purchasing → Purchase Orders** | Lập đơn, chọn kho, nhà cung cấp và dòng hàng theo đơn vị đã cấu hình. Bấm **Save**, rồi **Confirm**. |
| **Purchasing → Goods Receipts** | Chọn đơn mua đã xác nhận và dòng nguồn, nhập lượng nhận. **Save → Confirm → Post**. Có thể nhận phần lượng còn lại bằng một phiếu khác. Sau Post, lượng và giá trị phải xuất hiện trong báo cáo tồn. |
| **Sales → Sales Orders** | Chọn khách hàng, kho, hàng và lượng. **Save → Confirm**. Confirm đặt giữ toàn bộ lượng còn khả dụng và từ chối nếu thiếu. |
| **Sales → Deliveries** | Chọn đơn bán đã xác nhận, nhập một phần lượng đặt. **Save → Confirm → Post**. So sánh lượng đã giao và giữ chỗ còn lại trên đơn bán. |
| **Warehouse Transfers** | Chọn kho xuất/nhận. **Save → Confirm → Dispatch**. Kiểm tra hàng đi đường. Dùng **Receive** sau khi kho đích nhận để tăng tồn kho đích. |
| **Returns** | Chọn **Sales Return** và phiếu giao đã Post, hoặc **Purchase Return** và phiếu nhập đã Post. Chọn dòng nguồn và số lượng trả. **Save → Confirm → Post**. Kiểm tra lượng và giá trị theo giao dịch nguồn. |
| **Stock Adjustments and Scrap** | Chọn loại điều chỉnh hoặc loại hủy hàng, nhập lý do và dòng kho/hàng. **Save → Confirm → Post**. Kiểm tra lịch sử biến động và tồn. |
| **Stock Counts** | Nhập lượng đếm, **Save → Confirm** để chốt ảnh tồn, rồi **Post**. Nếu phát sinh biến động sau Confirm, lập ảnh chụp kiểm kê mới. |
| **Dashboard**, **Warehouse Reports** | Mở báo cáo tồn, ledger, reservation, in-transit và valuation. Đối chiếu theo kho/sản phẩm, dùng nút Excel ở báo cáo hoặc lưới có hỗ trợ. |
| **Attachments** | Chọn loại và bản ghi nguồn được cấp quyền, tải lên một tệp mẫu, rồi mở hoặc tải xuống. |
| **Administration → Roles, User Management, Warehouse Scope Grants** | Gán quyền cho role và gán kho cho user. Hai tài khoản mẫu chỉ có quyền theo kho đã gán. Xác minh bằng phiên trình duyệt riêng. |
| **Sales → Sales Orders** hoặc **Warehouse Transfers** | Ghi lại số chứng từ đã Save hoặc Dispatch. Stop, đóng PowerShell, mở phiên mới và Start. Mở lại đúng chứng từ, tiếp tục sửa hoặc nhận hàng theo trạng thái. |

## Backup, restore và cập nhật

Toolchain hiện hành là SDK 10.0.405 và cả hai runtime 10.0.16; kiểm tra `dotnet --list-sdks`, `dotnet --list-runtimes` trước Update, tải từ [Microsoft](https://dotnet.microsoft.com/en-us/download/dotnet/10.0). Theo [quyết định DEV-02 ngày 2026-12-09](../decisions/DEV-02-SINGLE-TOOLCHAIN.md), giai đoạn trước WHMS-06B dùng một toolchain hiện hành đã chốt; không còn yêu cầu lâu dài phải giữ SDK/runtime riêng của từng source lịch sử.

Start kiểm tra đúng runtime ghi trong release đã chọn. Với backup gắn với release dùng runtime cũ, lấy danh sách bản sao và tham chiếu, tạo lại release từ đúng commit lịch sử với toolchain hiện hành, rồi chọn ID thay thế khi restore.

```powershell
.\scripts\dev\Get-DevArtifactInventory.ps1
$mapping = .\scripts\dev\Prepare-DevRecoveryRelease.ps1 -BackupId <backup-id>
.\scripts\dev\Restore-Dev.ps1 -BackupId $mapping.BackupId -RebuiltReleaseId $mapping.ReplacementRelease
```

Prepare dựng lại release và xác minh khôi phục SQL, nội dung upload và HTTP trên workspace và LocalDB riêng. Script giữ nguyên manifest của backup và release gốc. Nếu prepare gặp lỗi, xem chẩn đoán trong cache hoặc thư mục `recovery-proofs` trước khi thử lại. Update giữa hai phiên bản runtime xác minh bản thay thế cho safety backup trước khi chạy migration. Nếu thao tác bị gián đoạn, xem `Pending.RecoveryMapping` và dùng đúng hai ID cùng `-Recover`.

Initialize và Prepare nhận `-CacheRoot` và `-ScratchRoot` để chọn cache dùng chung và đường dẫn build ngắn. Giữ hai thư mục ngoài workspace trial. Xem từng release, backup, generation SQL và dung lượng proof từ `Get-DevArtifactInventory.ps1` trước khi dùng `Clear-DevArtifacts.ps1 -WhatIf`.

Không Reset, Seed lại hay xóa workspace khi nâng cấp; dừng app, tạo và giữ backup đã kiểm chứng, rồi dùng Update trên commit đã được Owner chấp nhận. Hồ sơ MAINT-01 giữ nguyên những phiên bản đã thực sự chạy trong đợt nghiệm thu đó.

Dừng ứng dụng trước khi backup. Ghi lại BackupId. Nếu cần bản sao ngoài laptop, sao chép cả thư mục backup đã hoàn tất sang thiết bị được bảo vệ. Đưa thư mục đó về workspace đã tạo nó để khôi phục. Lệnh Restore kiểm tra danh tính và đường dẫn workspace ban đầu.

```powershell
.\scripts\dev\Stop-Dev.ps1
$backup = .\scripts\dev\Backup-Dev.ps1
.\scripts\dev\Restore-Dev.ps1 -BackupId $backup.Id
.\scripts\dev\Start-Dev.ps1
```

Restore quay lại thời điểm của bản backup và giữ generation cũ. Khi reset, chạy `Reset-Dev.ps1 -WhatIf` trước, rồi chạy `Reset-Dev.ps1` và chỉ nhập lại tên database nếu chấp nhận chuyển sang database trống.

Nếu LocalDB báo database đang dùng là `OFFLINE`, `RECOVERY_PENDING`, `SUSPECT`, `RESTORING` hoặc `EMERGENCY`, chỉ dùng lệnh dưới đây khi đã chọn đúng backup. LocalDB phải xác nhận đúng generation và đường dẫn MDF/LDF đã đăng ký, kể cả khi tệp tại một đường dẫn đã mất. Restore ghi nhận đường dẫn bị thiếu, giữ tệp và thư mục upload còn lại, rồi kiểm tra và chuyển sang database mới. Khi database đang `ONLINE`, restore thông thường vẫn tạo bản sao an toàn trước khi chuyển.

```powershell
.\scripts\dev\Restore-Dev.ps1 -BackupId <id> -Recover -RetainUnavailableDatabase
```

Nếu lần khôi phục bị ngắt sau khi ghi `Pending`, chạy lại với cùng BackupId và `-Recover`. Nếu có phiên bản schema khác, thêm `-UseBackupRelease` để chọn bản publish đã tạo backup.

Nếu mất đăng ký instance hoặc metadata trong `master` của LocalDB, lệnh dừng trước khi tạo database mới. Giữ workspace, các tệp còn lại và backup để khôi phục thông tin đăng ký trước khi thử lại.

```powershell
.\scripts\dev\Stop-Dev.ps1
git pull --ff-only
.\scripts\dev\Initialize-Dev.ps1 -Update
.\scripts\dev\Start-Dev.ps1
```

Luôn chọn nhánh đã được cập nhật và commit trước khi pull hoặc build. Initialize lấy đầu vào từ snapshot Git của commit đã chọn. Khi Update thất bại giữa migration, xem `Pending.SafetyBackup` trong Get-DevStatus và đọc log. Có thể chủ động khôi phục backup tương thích bằng `Restore-Dev.ps1 -BackupId <id> -Recover`. Khi cần quay về phiên bản trước một Update đã hoàn tất, dùng thêm `-UseBackupRelease` để kiểm tra và chọn đúng runtime đã tạo backup.

## Chẩn đoán

| Hiện tượng | Cách xử lý |
|---|---|
| SDK/runtime/Node/npm sai phiên bản | Dùng `dotnet --list-sdks`, `dotnet --list-runtimes`, `node -v` và `npm.cmd -v` để đối chiếu. Dùng `-NodeDirectory` cho bản cài riêng. |
| Thiếu SQL utility | Kiểm tra `Get-Command SqlLocalDB,sqlcmd`. Cài LocalDB và công cụ SQLCMD, rồi mở lại PowerShell. |
| Cổng bận | Xác định chương trình đang nghe bằng `Get-NetTCPConnection`. Kiểm tra workspace đã chạy hoặc chọn cổng khác cho workspace mới. |
| Restore NuGet/npm, generator hoặc TypeScript thất bại | Xem đường dẫn build.log được in. Sửa kết nối, pin hoặc lỗi compiler được báo, rồi chạy lại Initialize. |
| Migration hoặc restore giữa chừng | Xem `Pending`, log và backup đã xác minh. Nếu Initialize lần đầu bị gián đoạn, thử `Initialize-Dev.ps1 -Recover`. Khi ownership chưa được ghi nhận, giữ thư mục để chẩn đoán và sử dụng workspace/instance riêng mới. Với database đã có, dùng recovery có xác nhận. |
| App crash, mất điện hoặc chưa READY | Chạy Get-DevStatus, xem application-error.log và trạng thái LocalDB. Nếu không có Pending, chạy Stop rồi Start để làm mới tiến trình. SQL khôi phục giao dịch theo log khi mở lại database. |
| Workspace bị khóa | Chờ lệnh đang làm việc ở cửa sổ kia hoặc kiểm tra tiến trình đó. Thử lại sau khi nó thoát. |
| Thiếu dung lượng | Xem kích thước runtime/logs/backups. Chép backup cần giữ sang thiết bị khác và dùng Clear-DevArtifacts với ID cụ thể. |
| Quên mật khẩu | Dùng **Forgot password** với email đã cấu hình hoặc nhờ quản trị viên trial đổi mật khẩu trong **User Management**. Mail pickup lưu trong `data/<database-id>/mail` của workspace và chỉ người sở hữu tài khoản Windows nên đọc. |
| Chọn ổ đĩa khác | Khởi tạo workspace mới bằng `-Workspace` trên NTFS và đặt tên LocalDB instance riêng. Giữ nguyên workspace đang dùng và bản backup đã kiểm tra nếu cần tiếp tục truy cập dữ liệu cũ. Chuyển một workspace đã có sang đường dẫn mới cần diễn tập riêng. |

Để kiểm tra sau khi reboot, ghi lại số một Draft và một phiếu Posted, tạo backup, Stop, reboot Windows, rồi Start từ PowerShell mới. Mở đúng hai chứng từ và đối chiếu tồn, giá trị và giữ chỗ trước khi tiếp tục làm việc.
