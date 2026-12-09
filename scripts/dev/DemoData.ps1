function Add-DemoData([string]$Profile, $Session, [string]$Url, $ScopedCredentials, [scriptblock]$Resume) {
    function Post([string]$Path, $Body) { Invoke-TrialHttp $Session $Url "Services/$Path" $Body }
    function Create([string]$Path, $Entity) { (Post "$Path/Create" @{ Entity = $Entity }).EntityId }
    function Master([string]$Name, $Entity) { Create "MasterData/$Name" $Entity }
    function MoveDocument([string]$Route, [string]$Action, $Document, [string]$OperationId, [string]$Reason) {
        $request = @{ Id = $Document.Id; Revision = $Document.Revision }
        if ($OperationId) { $request.OperationId = $OperationId }
        if ($Reason) { $request.Reason = $Reason }
        Post "$Route/$Action" $request
    }
    $warehouses = @('Kho tổng', 'Kho bán hàng', 'Kho chi nhánh' | ForEach-Object { Master Warehouse @{ Name = $_ } })
    $units = @('Chai', 'Gói', 'Thùng', 'Lốc', 'Túi' | ForEach-Object { Master UnitMeasure @{ Name = $_ } })
    $groups = @('Nước uống','Nước giải khát','Mì ăn liền','Dầu ăn','Hàng tiêu dùng' | ForEach-Object {
        Master ProductGroup @{ Name = $_ }
    })
    $names = @(
        @('Nước suối 350 ml','Nước suối 500 ml','Nước khoáng 500 ml','Nước suối 1,5 l','Nước khoáng 1 l'),
        @('Trà chanh 450 ml','Soda gừng 330 ml','Nước cam 350 ml','Trà đào 450 ml','Nước dừa 330 ml'),
        @('Mì tôm chua cay','Mì gà nấm','Mì bò rau thơm','Bún riêu gói','Phở bò gói'),
        @('Dầu đậu nành 1 l','Dầu hướng dương 1 l','Dầu cải 1 l','Dầu mè 250 ml','Dầu đậu phộng 1 l'),
        @('Khăn giấy bỏ túi','Bột giặt 400 g','Đường cát 1 kg','Muối hạt 500 g','Khăn ướt 20 miếng')
    )
    $products = @(for ($group = 0; $group -lt $groups.Count; $group++) {
        for ($index = 0; $index -lt $names[$group].Count; $index++) {
            $unit = if ($group -eq 2) { $units[1] } elseif ($group -eq 4) { $units[4] } else { $units[0] }
            $id = Master Product @{ Name = $names[$group][$index]; BaseUnitMeasureId = $unit
                ProductGroupId = $groups[$group]; UnitPriceText = [string](12000 + 5000*$group + 1000*$index); Physical = $true }
            if ($index -lt 3) {
                $factor = if ($group -eq 2) { '30' } elseif ($group -eq 3) { '12' } else { '10' }
                $null = Master ProductUnitConversion @{ ProductId = $id; UnitMeasureId = $units[2]; FactorText = $factor }
            }
            @{ Id = $id; Unit = $unit }
        }
    })
    $vendorGroup = Master VendorGroup @{ Name = 'Nhà phân phối nội địa' }
    $vendorCategory = Master VendorCategory @{ Name = 'Hàng tiêu dùng' }
    $customerCategory = Master CustomerCategory @{ Name = 'Kênh thương mại' }
    $vendors = @(1..5 | ForEach-Object {
        Master Vendor @{ Name = "Nhà cung cấp mẫu $_"; VendorGroupId = $vendorGroup
            VendorCategoryId = $vendorCategory; EmailAddress = "ncc$_@example.test"
            Street = "Lô mẫu NCC-$_"; City = 'Đà Nẵng'; State = 'Đà Nẵng'; ZipCode = '00000'; PhoneNumber = '0000000000' }
    })
    $customers = @('Bán lẻ','Đại lý','Siêu thị' | ForEach-Object {
        $name = $_
        $customerGroup = Master CustomerGroup @{ Name = $name }
        1..5 | ForEach-Object {
            Master Customer @{ Name = "$name mẫu $_"; CustomerGroupId = $customerGroup; CustomerCategoryId = $customerCategory
                EmailAddress = "kh-$customerGroup-$_@example.test"; Street = "Lô mẫu KH-$_"
                City = 'Đà Nẵng'; State = 'Đà Nẵng'; ZipCode = '00000'; PhoneNumber = '0000000000' }
        }
    })
    $roles = @{}
    $grants = @('Warehouse:View','MasterData:Read')
    $work = $grants + @('Warehouse:Create','Warehouse:Update','Warehouse:Confirm','Warehouse:Post')
    $permissionSets = [ordered]@{
        'Mua hàng' = $work; 'Bán hàng' = $work; 'Nhân viên kho' = $work
        'Quản lý kho' = $work + @('Warehouse:Cancel','Warehouse:Close','Warehouse:Reverse','Warehouse:Export')
        'Xem báo cáo' = $grants + 'Warehouse:Export'
    }
    foreach ($role in $permissionSets.Keys) {
        $roleId = Create 'Administration/Role' @{ RoleName = "Demo - $role" }
        $null = Post 'Administration/RolePermission/Update' @{ RoleID = $roleId; Permissions = $permissionSets[$role] }
        $roles[$role] = $roleId
    }
    for ($i = 0; $i -lt $ScopedCredentials.Count; $i++) {
        $scoped = $ScopedCredentials[$i]
        $secret = $scoped.GetNetworkCredential().Password
        $userId = Create 'Administration/User' @{ Username = $scoped.UserName; DisplayName = "Nhân viên kho mẫu $($i + 1)"
            Email = "$($scoped.UserName)@example.test"; Password = $secret; PasswordConfirm = $secret }
        $null = Post 'Administration/UserRole/Update' @{ UserID = $userId; Roles = @($roles['Nhân viên kho']) }
        $null = Create 'WarehouseSecurity/UserWarehouseGrant' @{ UserId = $userId; WarehouseId = $warehouses[$i]; AllWarehouses = $false }
        $scopedSession = Connect-TrialUser $Url $scoped
        $null = Invoke-TrialHttp $scopedSession $Url 'Services/MasterData/Warehouse/Retrieve' @{ EntityId = $warehouses[$i] }
        $null = Invoke-TrialHttp $scopedSession $Url 'Services/MasterData/Warehouse/Retrieve' @{
            EntityId = $warehouses[1 - $i]
        } 'EntityNotFound'
        $product = $products[0]
        $null = Invoke-TrialHttp $scopedSession $Url 'Services/Purchasing/PurchaseOrder/Create' @{
            WarehouseId = $warehouses[1 - $i]; VendorId = $vendors[0]; OrderDate = [DateTime]::Today.ToString('yyyy-MM-dd')
            Lines = @(@{ LineId = '1'; ProductId = $product.Id; UnitMeasureId = $product.Unit; Quantity = '1'; UnitPrice = '10000' })
        } 'WarehouseScopeDenied'
    }
    $result = @{ Warehouses = $warehouses; Units = $units; Products = $products; Roles = $roles; Vendors = $vendors; Customers = $customers }
    if ($Profile -eq 'MasterDataOnly') { return $result }

    $date = [DateTime]::Today.ToString('yyyy-MM-dd')
    $po = 'Purchasing/PurchaseOrder'
    $gr = 'Purchasing/PurchaseReceipt'
    $so = 'Sales/SalesOrder'
    $delivery = 'Sales/SalesDelivery'
    $transfer = 'Transfers/WarehouseTransfer'
    $product = $products[0]
    $line = @{ LineId = '1'; ProductId = $product.Id; UnitMeasureId = $units[2]; Quantity = '15'; UnitPrice = '100000' }
    $order = MoveDocument $po Confirm (Post "$po/Create" @{
        WarehouseId = $warehouses[0]; VendorId = $vendors[0]; OrderDate = $date; Lines = @($line)
    })
    $receiptIndex = 0
    foreach ($quantity in '10','5') {
        $receiptIndex++
        $doc = Post "$gr/Create" @{ PurchaseOrderId = $order.Id; DocumentDate = $date; Lines = @(
            @{ LineId = '1'; PurchaseOrderLineId = '1'; UnitMeasureId = $units[2]; Quantity = $quantity }) }
        $doc = MoveDocument $gr Confirm $doc
        $null = MoveDocument $gr Post $doc "b338c436-6200-4885-bd53-fc00411c000$receiptIndex"
    }
    $line.Quantity = '6'
    $saleRequest = @{ WarehouseId = $warehouses[0]; CustomerId = $customers[0]; OrderDate = $date; Lines = @($line) }
    $sale = MoveDocument $so Confirm (Post "$so/Create" $saleRequest)
    $shipment = Post "$delivery/Create" @{ SalesOrderId = $sale.Id; DocumentDate = $date; Lines = @(
        @{ LineId = '1'; SalesOrderLineId = '1'; UnitMeasureId = $units[2]; Quantity = '4' }) }
    $shipment = MoveDocument $delivery Post (MoveDocument $delivery Confirm $shipment) 'b338c436-6200-4885-bd53-fc00411c0003'
    $move = Post "$transfer/Create" @{ SourceWarehouseId = $warehouses[0]; DestinationWarehouseId = $warehouses[1]
        DocumentDate = $date; Lines = @(@{ ProductId = $product.Id; UnitMeasureId = $units[2]; Quantity = '3' }) }
    $move = MoveDocument $transfer Confirm $move
    if ($Profile -eq 'ReadyToOperate') {
        $move = MoveDocument $transfer Dispatch $move 'b338c436-6200-4885-bd53-fc00411c0004'
        $result.DraftSalesOrder = (Post "$so/Create" $saleRequest).Id
    } else {
        $Session = & $Resume
        $doc = Post "$delivery/Create" @{ SalesOrderId = $sale.Id; DocumentDate = $date; Lines = @(
            @{ LineId = '1'; SalesOrderLineId = '1'; UnitMeasureId = $units[2]; Quantity = '2' }) }
        $null = MoveDocument $delivery Post (MoveDocument $delivery Confirm $doc) 'b338c436-6200-4885-bd53-fc00411c0005'
        $move = MoveDocument $transfer Dispatch $move 'b338c436-6200-4885-bd53-fc00411c0004'
        $Session = & $Resume
        $move = MoveDocument $transfer Receive $move 'b338c436-6200-4885-bd53-fc00411c0006'
        $return = 'Returns/CommercialReturn'
        $doc = Post "$return/Create" @{ Kind = 'SalesReturn'; SourceId = $shipment.Id; DocumentDate = $date
            Lines = @(@{ SourceLineId = '1'; UnitMeasureId = $product.Unit; Quantity = '5' }) }
        $null = MoveDocument $return Post (MoveDocument $return Confirm $doc) 'b338c436-6200-4885-bd53-fc00411c0007'
        $adjustment = 'Adjustments/StockAdjustment'
        $doc = Post "$adjustment/Create" @{ Kind = 2; Reason = 'Điều chỉnh mẫu'; DocumentDate = $date
            Lines = @(@{ WarehouseId = $warehouses[1]; ProductId = $product.Id; UnitMeasureId = $product.Unit; Quantity = '2' }) }
        $null = MoveDocument $adjustment Post (MoveDocument $adjustment Confirm $doc) 'b338c436-6200-4885-bd53-fc00411c0008'
        $doc = Post "$adjustment/Create" @{ Kind = 3; Reason = 'Hàng mẫu hỏng'; DocumentDate = $date; ScrapWarehouseId = $warehouses[0]
            Lines = @(@{ ProductId = $product.Id; UnitMeasureId = $product.Unit; Quantity = '3' }) }
        $null = MoveDocument $adjustment Post (MoveDocument $adjustment Confirm $doc) 'b338c436-6200-4885-bd53-fc00411c0009'
        $count = 'StockCounts/StockCount'
        $doc = Post "$count/Create" @{ WarehouseId = $warehouses[1]; DocumentDate = $date
            Lines = @(@{ ProductId = $product.Id; UnitMeasureId = $product.Unit; CountedQuantity = '30' }) }
        $doc = MoveDocument $count Post (MoveDocument $count Confirm $doc) 'b338c436-6200-4885-bd53-fc00411c0010'
        $null = MoveDocument $count Reverse $doc 'b338c436-6200-4885-bd53-fc00411c0011' 'Đảo kiểm kê mẫu'
    }
    $result.PurchaseOrder = $order.Id
    $result.SalesOrder = $sale.Id
    $result.FirstDelivery = $shipment.Id
    $result.Transfer = $move.Id
    $result
}
