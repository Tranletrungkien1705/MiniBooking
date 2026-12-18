import React, { useEffect, useRef, useState } from 'react';
import { api, exportTable, fmtDate, fmtMoney } from '../api';
import { Icon, Modal, PaginationBar } from '../components/UiKit';
import { useVinaPageExport } from '../vinacore-ui';

const SKILL_COLUMNS = ['Bảo dưỡng nhanh', 'Máy gầm', 'Điện & Chẩn đoán', 'Đồng sơn', 'Lốp & Cân chỉnh', 'EV', 'Bảo hành điện tử', 'Đổi trả NSX'];

const MASTER_CONFIGS = {
  bays: {
    title: 'Khoang dịch vụ & Cầu nâng (Service Bays)',
    subtitle: 'Quản lý công suất cầu nâng, trạng thái bảo trì, hỗ trợ xe điện EV & định mức tiếp nhận',
    endpoint: '/api/v1/masters/bays', // mapped below to /api/bays
    apiList: '/api/bays',
    apiSave: '/api/bays',
    apiDelete: (row) => `/api/bays/${encodeURIComponent(row.code)}`,
    keyField: 'code',
    columns: [
      { key: 'code', label: 'Mã khoang', mono: true },
      { key: 'name', label: 'Tên khoang' },
      { key: 'bayType', label: 'Loại khoang' },
      { key: 'bayGroup', label: 'Nhóm' },
      { key: 'dealerCode', label: 'Chi nhánh' },
      { key: 'capacityPerSlot', label: 'Công suất/slot', num: true },
      { key: 'liftCapacityTon', label: 'Tải cầu (tấn)', num: true },
      { key: 'evHighVoltageReady', label: 'EV Cao áp', render: (v) => (v ? 'Có' : 'Không') },
      { key: 'maintenanceStatus', label: 'Tình trạng' },
      { key: 'active', label: 'Hoạt động', render: (v) => (v ? 'Hoạt động' : 'Tạm khóa') }
    ],
    fields: [
      { key: 'code', label: 'Mã khoang *', required: true, editLocked: true },
      { key: 'name', label: 'Tên khoang *', required: true },
      { key: 'bayType', label: 'Loại khoang', type: 'select', options: ['Bảo dưỡng nhanh', 'Máy gầm', 'Điện & Chẩn đoán', 'Đồng sơn', 'Lốp & Cân chỉnh', 'Bảo hành điện tử', 'Tiếp nhận nhanh'] },
      { key: 'bayGroup', label: 'Nhóm khoang', type: 'select', options: ['EM', 'SCC', 'BP', 'EV'] },
      { key: 'dealerCode', label: 'Chi nhánh', default: 'VN001' },
      { key: 'capacityPerSlot', label: 'Công suất/slot', type: 'number', default: 1 },
      { key: 'liftCapacityTon', label: 'Tải trọng cầu (tấn)', type: 'number', default: 4 },
      { key: 'maintenanceStatus', label: 'Tình trạng cầu nâng', type: 'select', options: ['Ready', 'Maintenance', 'Broken'], default: 'Ready' },
      { key: 'supportedServiceCodes', label: 'Mã dịch vụ hỗ trợ' },
      { key: 'evHighVoltageReady', label: 'Sẵn sàng xe điện EV', type: 'checkbox', default: false },
      { key: 'active', label: 'Đang hoạt động', type: 'checkbox', default: true }
    ]
  },
  engineers: {
    title: 'Kỹ thuật viên, Chứng chỉ & Ma trận Kỹ năng',
    subtitle: 'Quản lý danh sách KTV, chứng chỉ hành nghề, hiệu suất chuẩn & ma trận kỹ năng phân lịch',
    apiList: '/api/engineers',
    apiSave: '/api/engineers',
    apiDelete: (row) => `/api/engineers/${encodeURIComponent(row.code)}`,
    keyField: 'code',
    showSkillMatrix: true,
    columns: [
      { key: 'code', label: 'Mã KTV', mono: true },
      { key: 'name', label: 'Họ và tên' },
      { key: 'skill', label: 'Chuyên môn chính' },
      { key: 'skillLevel', label: 'Cấp bậc' },
      { key: 'teamCode', label: 'Tổ đội' },
      { key: 'efficiencyRate', label: 'Hệ số hiệu suất', num: true },
      { key: 'dailyStdMinutes', label: 'Định mức phút/ngày', num: true },
      { key: 'defaultBayCode', label: 'Khoang mặc định', mono: true },
      { key: 'dealerCode', label: 'Chi nhánh' },
      { key: 'active', label: 'Trạng thái', render: (v) => (v ? 'Đang trực' : 'Nghỉ') }
    ],
    fields: [
      { key: 'code', label: 'Mã KTV *', required: true, editLocked: true },
      { key: 'name', label: 'Họ và tên *', required: true },
      { key: 'skill', label: 'Chuyên môn chính' },
      { key: 'skillLevel', label: 'Cấp bậc', type: 'select', options: ['Junior', 'Senior', 'Master', 'EV-Spec'], default: 'Senior' },
      { key: 'teamCode', label: 'Tổ đội', default: 'TEAM-EM' },
      { key: 'dealerCode', label: 'Chi nhánh', default: 'VN001' },
      { key: 'phone', label: 'Số điện thoại' },
      { key: 'email', label: 'Email' },
      { key: 'skillTags', label: 'Danh sách kỹ năng (phân cách dấu phẩy)' },
      { key: 'certificationNo', label: 'Số chứng chỉ' },
      { key: 'efficiencyRate', label: 'Hệ số hiệu suất (VD: 1.1)', type: 'number', step: '0.05', default: 1.05 },
      { key: 'dailyStdMinutes', label: 'Định mức phút/ngày', type: 'number', default: 480 },
      { key: 'defaultBayCode', label: 'Khoang mặc định' },
      { key: 'active', label: 'Đang hoạt động', type: 'checkbox', default: true }
    ]
  },
  services: {
    title: 'Gói Dịch vụ & Định mức Giờ công (Service Catalog)',
    subtitle: 'Chuẩn hóa thời lượng, thời gian đệm, giờ công tiêu chuẩn, kiểm tra phụ tùng & tiền cọc',
    apiList: '/api/v1/masters/service-catalogs',
    apiSave: '/api/v1/masters/service-catalogs',
    apiDelete: (row) => `/api/v1/masters/service-catalogs/${encodeURIComponent(row.serviceCode)}`,
    keyField: 'serviceCode',
    columns: [
      { key: 'serviceCode', label: 'Mã gói', mono: true },
      { key: 'name', label: 'Tên gói dịch vụ' },
      { key: 'category', label: 'Nhóm' },
      { key: 'requiredBayType', label: 'Loại khoang YC' },
      { key: 'standardLaborHours', label: 'Giờ công chuẩn', num: true },
      { key: 'stdDurationMinutes', label: 'Thời lượng (p)', num: true },
      { key: 'bufferMinutes', label: 'Đệm (p)', num: true },
      { key: 'baseLaborFee', label: 'Tiền công', render: (v) => fmtMoney(v) },
      { key: 'estimatedTotalCost', label: 'Dự toán trọn gói', render: (v) => fmtMoney(v) },
      { key: 'depositAmount', label: 'Tiền cọc', render: (v, r) => (r.depositRequired ? fmtMoney(v) : 'Không') }
    ],
    fields: [
      { key: 'serviceCode', label: 'Mã gói dịch vụ *', required: true, editLocked: true },
      { key: 'name', label: 'Tên gói dịch vụ *', required: true },
      { key: 'category', label: 'Nhóm dịch vụ', type: 'select', options: ['Bảo dưỡng', 'Sửa chữa', 'Đồng sơn', 'EV', 'Bảo hành', 'Đổi trả NSX'], default: 'Bảo dưỡng' },
      { key: 'requiredBayType', label: 'Loại khoang yêu cầu', type: 'select', options: ['Bảo dưỡng nhanh', 'Máy gầm', 'Điện & Chẩn đoán', 'Đồng sơn', 'Lốp & Cân chỉnh', 'Bảo hành điện tử'], default: 'Bảo dưỡng nhanh' },
      { key: 'requiredSkillTag', label: 'Kỹ năng yêu cầu' },
      { key: 'stdDurationMinutes', label: 'Thời lượng chuẩn (phút)', type: 'number', default: 60 },
      { key: 'bufferMinutes', label: 'Thời gian đệm (phút)', type: 'number', default: 15 },
      { key: 'standardLaborHours', label: 'Giờ công chuẩn (FRT)', type: 'number', step: '0.25', default: 1.0 },
      { key: 'baseLaborFee', label: 'Tiền công cơ bản (VND)', type: 'number', step: '50000', default: 450000 },
      { key: 'estimatedTotalCost', label: 'Tổng dự toán (VND)', type: 'number', step: '50000', default: 1500000 },
      { key: 'partsKitCode', label: 'Mã bộ phụ tùng (PartsKit)' },
      { key: 'depositAmount', label: 'Mức tiền cọc (VND)', type: 'number', step: '100000', default: 0 },
      { key: 'requiresPartsPreCheck', label: 'Kiểm tra phụ tùng T-24h', type: 'checkbox', default: false },
      { key: 'depositRequired', label: 'Yêu cầu đặt cọc', type: 'checkbox', default: false },
      { key: 'active', label: 'Đang áp dụng', type: 'checkbox', default: true }
    ]
  },
  dealers: {
    title: 'Chi nhánh & Cấu hình Xưởng dịch vụ (Dealers / Workshops)',
    subtitle: 'Giờ mở/đóng cửa, nghỉ trưa, bước nhảy slot, tỷ lệ Walk-in & ngưỡng No-Show Grace',
    apiList: '/api/v1/masters/dealers',
    apiSave: '/api/v1/masters/dealers',
    apiDelete: (row) => `/api/v1/masters/dealers/${encodeURIComponent(row.code)}`,
    keyField: 'code',
    columns: [
      { key: 'code', label: 'Mã xưởng', mono: true },
      { key: 'name', label: 'Tên chi nhánh / Xưởng' },
      { key: 'workshopType', label: 'Mô hình' },
      { key: 'province', label: 'Tỉnh/TP' },
      { key: 'hotline', label: 'Hotline', mono: true },
      { key: 'openTime', label: 'Giờ mở', render: (v, r) => `${v} - ${r.closeTime}` },
      { key: 'walkInQuotaPct', label: 'Quota Walk-in (%)', num: true },
      { key: 'graceMinutes', label: 'Grace (phút)', num: true },
      { key: 'maxRescheduleCount', label: 'Dời tối đa', num: true },
      { key: 'active', label: 'Hoạt động', render: (v) => (v ? 'Mở' : 'Đóng') }
    ],
    fields: [
      { key: 'code', label: 'Mã chi nhánh *', required: true, editLocked: true },
      { key: 'name', label: 'Tên xưởng dịch vụ *', required: true },
      { key: 'workshopType', label: 'Mô hình', type: 'select', options: ['3S', '2S', 'QuickService'], default: '3S' },
      { key: 'province', label: 'Tỉnh/Thành phố', default: 'Hà Nội' },
      { key: 'address', label: 'Địa chỉ' },
      { key: 'hotline', label: 'Hotline' },
      { key: 'email', label: 'Email CSKH' },
      { key: 'openTime', label: 'Giờ mở cửa', default: '07:30' },
      { key: 'closeTime', label: 'Giờ đóng cửa', default: '17:30' },
      { key: 'lunchStart', label: 'Nghỉ trưa từ', default: '12:00' },
      { key: 'lunchEnd', label: 'Nghỉ trưa đến', default: '13:00' },
      { key: 'walkInQuotaPct', label: 'Quota Walk-in (%)', type: 'number', default: 20 },
      { key: 'graceMinutes', label: 'Ngưỡng trễ No-Show (phút)', type: 'number', default: 30 },
      { key: 'maxRescheduleCount', label: 'Số lần dời lịch tối đa', type: 'number', default: 2 },
      { key: 'active', label: 'Đang hoạt động', type: 'checkbox', default: true }
    ]
  },
  'care-templates': {
    title: 'Mẫu Chăm sóc & Quy tắc Nhắc bảo dưỡng (5k / 10k / 20k / 40k km)',
    subtitle: 'Cấu hình quy tắc tự động sinh nhắc sau dịch vụ, mẫu tin ZNS & kênh ưu tiên',
    apiList: '/api/v1/masters/care-templates',
    apiSave: '/api/v1/masters/care-templates',
    apiDelete: (row) => `/api/v1/masters/care-templates/${encodeURIComponent(row.ruleCode)}`,
    keyField: 'ruleCode',
    columns: [
      { key: 'ruleCode', label: 'Mã quy tắc', mono: true },
      { key: 'name', label: 'Tên mẫu chăm sóc' },
      { key: 'careType', label: 'Loại nhắc' },
      { key: 'triggerEvent', label: 'Sự kiện kích hoạt' },
      { key: 'intervalKm', label: 'Mốc km', num: true },
      { key: 'offsetDays', label: 'Số ngày (+/-)', num: true },
      { key: 'channelPriority', label: 'Thứ tự kênh' },
      { key: 'znsTemplateId', label: 'Mẫu ZNS', mono: true },
      { key: 'active', label: 'Kích hoạt', render: (v) => (v ? 'Bật' : 'Tắt') }
    ],
    fields: [
      { key: 'ruleCode', label: 'Mã quy tắc *', required: true, editLocked: true },
      { key: 'name', label: 'Tên quy tắc *', required: true },
      { key: 'careType', label: 'Loại nhắc', type: 'select', options: ['Maintenance', 'CSAT72h', 'Insurance', 'WarrantyExpiry', 'NoShowFollowUp'], default: 'Maintenance' },
      { key: 'triggerEvent', label: 'Sự kiện', type: 'select', options: ['OdometerDue', 'AfterDoneDays', 'CSAT72h', 'InsuranceExpiry', 'WarrantyExpiry'], default: 'OdometerDue' },
      { key: 'intervalKm', label: 'Mốc số km (VD: 5000, 10000)', type: 'number', default: 5000 },
      { key: 'offsetDays', label: 'Số ngày lệch (+/-)', type: 'number', default: 180 },
      { key: 'channelPriority', label: 'Kênh ưu tiên', default: 'Zalo>SMS>Call' },
      { key: 'znsTemplateId', label: 'ZNS Template ID' },
      { key: 'maxRetries', label: 'Số lần thử tối đa', type: 'number', default: 3 },
      { key: 'messageTemplate', label: 'Nội dung mẫu tin nhắn' },
      { key: 'active', label: 'Đang kích hoạt', type: 'checkbox', default: true }
    ]
  },
  advisors: {
    title: 'Cố vấn Dịch vụ & Điều phối viên (Service Advisors)',
    subtitle: 'Quản lý năng lực tiếp nhận đồng thời của CVDV, Điều phối viên & Quản đốc',
    apiList: '/api/v1/masters/advisors',
    apiSave: '/api/v1/masters/advisors',
    apiDelete: (row) => `/api/v1/masters/advisors/${encodeURIComponent(row.code)}`,
    keyField: 'code',
    columns: [
      { key: 'code', label: 'Mã CVDV', mono: true },
      { key: 'fullName', label: 'Họ và tên' },
      { key: 'roleType', label: 'Vai trò' },
      { key: 'dealerCode', label: 'Chi nhánh' },
      { key: 'phone', label: 'SĐT', mono: true },
      { key: 'maxConcurrentCheckIns', label: 'Tiếp nhận đồng thời', num: true },
      { key: 'dailyCapacityCount', label: 'Định mức xe/ngày', num: true },
      { key: 'shiftGroup', label: 'Ca làm việc' },
      { key: 'active', label: 'Trạng thái', render: (v) => (v ? 'Hoạt động' : 'Nghỉ') }
    ],
    fields: [
      { key: 'code', label: 'Mã CVDV *', required: true, editLocked: true },
      { key: 'fullName', label: 'Họ và tên *', required: true },
      { key: 'roleType', label: 'Vai trò', type: 'select', options: ['Advisor', 'Dispatcher', 'Foreman'], default: 'Advisor' },
      { key: 'dealerCode', label: 'Chi nhánh', default: 'VN001' },
      { key: 'phone', label: 'Số điện thoại' },
      { key: 'email', label: 'Email' },
      { key: 'maxConcurrentCheckIns', label: 'Số xe tiếp nhận cùng lúc', type: 'number', default: 3 },
      { key: 'dailyCapacityCount', label: 'Định mức xe/ngày', type: 'number', default: 16 },
      { key: 'shiftGroup', label: 'Ca làm việc', default: 'Hành chính' },
      { key: 'active', label: 'Đang hoạt động', type: 'checkbox', default: true }
    ]
  },
  customers: {
    title: 'Khách hàng Dịch vụ & Hồ sơ Xe / VIN',
    subtitle: 'Hồ sơ 360 độ khách hàng, số Odo, hạn bảo hành/bảo hiểm, Recall & Consent NĐ 13/2023',
    apiList: '/api/v1/masters/customers',
    apiSave: '/api/v1/masters/customers',
    apiDelete: (row) => `/api/v1/masters/customers/${encodeURIComponent(row.customerCode)}`,
    keyField: 'customerCode',
    columns: [
      { key: 'customerCode', label: 'Mã KH', mono: true },
      { key: 'fullName', label: 'Khách hàng' },
      { key: 'phone', label: 'SĐT', mono: true },
      { key: 'tier', label: 'Hạng' },
      { key: 'plate', label: 'Biển số', mono: true },
      { key: 'vin', label: 'Số khung VIN', mono: true },
      { key: 'model', label: 'Dòng xe' },
      { key: 'fuelType', label: 'Nhiên liệu' },
      { key: 'odometerLast', label: 'Odo gần nhất', num: true },
      { key: 'noShowCount', label: 'Số lần No-Show', num: true }
    ],
    fields: [
      { key: 'customerCode', label: 'Mã khách hàng *', required: true, editLocked: true },
      { key: 'fullName', label: 'Họ tên *', required: true },
      { key: 'phone', label: 'Số điện thoại *', required: true },
      { key: 'email', label: 'Email' },
      { key: 'customerType', label: 'Phân loại', type: 'select', options: ['Cá nhân', 'Doanh nghiệp', 'Bảo hiểm'], default: 'Cá nhân' },
      { key: 'tier', label: 'Hạng thành viên', type: 'select', options: ['Standard', 'Silver', 'Gold', 'VIP'], default: 'Standard' },
      { key: 'vin', label: 'Số khung (VIN)' },
      { key: 'plate', label: 'Biển số' },
      { key: 'brand', label: 'Hãng xe', default: 'Hyundai' },
      { key: 'model', label: 'Dòng xe' },
      { key: 'fuelType', label: 'Nhiên liệu', type: 'select', options: ['Xăng', 'Dầu', 'Hybrid', 'EV'], default: 'Xăng' },
      { key: 'odometerLast', label: 'Số km hiện tại', type: 'number', default: 10000 },
      { key: 'activeRecallCode', label: 'Chiến dịch Recall (nếu có)' },
      { key: 'znsOptIn', label: 'Nhận tin ZNS', type: 'checkbox', default: true },
      { key: 'active', label: 'Hoạt động', type: 'checkbox', default: true }
    ]
  },
  blocks: {
    title: 'Ngày nghỉ Lễ & Chặn lịch Khoang (Calendar Blocks)',
    subtitle: 'Khóa lịch bảo trì cầu nâng, hiệu chuẩn thiết bị hoặc nghỉ lễ toàn xưởng',
    apiList: '/api/v1/masters/blocks',
    apiSave: '/api/v1/masters/blocks',
    apiDelete: (row) => `/api/v1/masters/blocks/${encodeURIComponent(row.blockCode)}`,
    keyField: 'blockCode',
    columns: [
      { key: 'blockCode', label: 'Mã chặn lịch', mono: true },
      { key: 'dealerCode', label: 'Chi nhánh' },
      { key: 'blockScope', label: 'Phạm vi' },
      { key: 'bayCode', label: 'Khoang', mono: true },
      { key: 'blockType', label: 'Loại chặn' },
      { key: 'startDateTime', label: 'Từ lúc', render: (v) => fmtDate(v) },
      { key: 'endDateTime', label: 'Đến lúc', render: (v) => fmtDate(v) },
      { key: 'reason', label: 'Lý do' },
      { key: 'active', label: 'Hiệu lực', render: (v) => (v ? 'Đang chặn' : 'Hết hiệu lực') }
    ],
    fields: [
      { key: 'blockCode', label: 'Mã chặn lịch *', required: true, editLocked: true },
      { key: 'dealerCode', label: 'Chi nhánh', default: 'VN001' },
      { key: 'blockScope', label: 'Phạm vi', type: 'select', options: ['Theo khoang', 'Toàn xưởng'], default: 'Theo khoang' },
      { key: 'bayCode', label: 'Mã khoang (nếu theo khoang)' },
      { key: 'blockType', label: 'Loại chặn', type: 'select', options: ['Bảo trì cầu nâng', 'Lễ Tết', 'Đào tạo', 'Sự kiện'], default: 'Bảo trì cầu nâng' },
      { key: 'startDateTime', label: 'Từ ngày giờ *', type: 'datetime-local', required: true, default: `${new Date().toISOString().slice(0, 10)}T08:00` },
      { key: 'endDateTime', label: 'Đến ngày giờ *', type: 'datetime-local', required: true, default: `${new Date().toISOString().slice(0, 10)}T12:00` },
      { key: 'reason', label: 'Lý do chi tiết *', required: true },
      { key: 'active', label: 'Đang hiệu lực', type: 'checkbox', default: true }
    ]
  },
  reasons: {
    title: 'Mã Lý do Hủy / Dời / No-Show / Đóng CSKH',
    subtitle: 'Chuẩn hóa nguyên nhân phân tách lỗi Khách hàng, Xưởng hay Thiếu phụ tùng',
    apiList: '/api/v1/masters/reason-codes',
    apiSave: '/api/v1/masters/reason-codes',
    apiDelete: (row) => `/api/v1/masters/reason-codes/${encodeURIComponent(row.code)}`,
    keyField: 'code',
    columns: [
      { key: 'code', label: 'Mã lý do', mono: true },
      { key: 'category', label: 'Nhóm' },
      { key: 'name', label: 'Tên lý do' },
      { key: 'faultAttribution', label: 'Phân bổ trách nhiệm' },
      { key: 'penaltyApplies', label: 'Phạt cọc', render: (v) => (v ? 'Có' : 'Không') },
      { key: 'requireManagerApproval', label: 'Duyệt Quản đốc', render: (v) => (v ? 'Bắt buộc' : 'Không') },
      { key: 'active', label: 'Trạng thái', render: (v) => (v ? 'Áp dụng' : 'Ngưng') }
    ],
    fields: [
      { key: 'code', label: 'Mã lý do *', required: true, editLocked: true },
      { key: 'category', label: 'Nhóm', type: 'select', options: ['Cancel', 'NoShow', 'Reschedule', 'CareClose'], default: 'Cancel' },
      { key: 'name', label: 'Diễn giải lý do *', required: true },
      { key: 'faultAttribution', label: 'Trách nhiệm', type: 'select', options: ['Khách hàng', 'Xưởng', 'Thiếu phụ tùng', 'Bất khả kháng'], default: 'Khách hàng' },
      { key: 'sortOrder', label: 'Thứ tự', type: 'number', default: 1 },
      { key: 'penaltyApplies', label: 'Áp dụng khấu trừ cọc', type: 'checkbox', default: false },
      { key: 'requireManagerApproval', label: 'Cần Quản đốc duyệt', type: 'checkbox', default: false },
      { key: 'active', label: 'Đang áp dụng', type: 'checkbox', default: true }
    ]
  },
  shifts: {
    title: 'Lịch làm việc & Ca trực Kỹ thuật viên (Technician Shifts)',
    subtitle: 'Quản lý ca làm việc, giờ nghỉ trưa, phép năm/đào tạo và khoang phân công trong ngày',
    apiList: '/api/v1/masters/shifts',
    apiSave: '/api/v1/masters/shifts',
    apiDelete: (row) => `/api/v1/masters/shifts/${row.id}`,
    keyField: 'id',
    columns: [
      { key: 'workDate', label: 'Ngày trực', render: (v) => fmtDate(v) },
      { key: 'dealerCode', label: 'Chi nhánh' },
      { key: 'engineerCode', label: 'Mã KTV', mono: true },
      { key: 'engineerName', label: 'Họ tên KTV' },
      { key: 'shiftCode', label: 'Ca trực' },
      { key: 'startTime', label: 'Giờ làm', render: (v, r) => `${v} - ${r.endTime}` },
      { key: 'breakStart', label: 'Nghỉ trưa', render: (v, r) => `${v} - ${r.breakEnd}` },
      { key: 'shiftStatus', label: 'Tình trạng' },
      { key: 'overrideBayCode', label: 'Khoang gán', mono: true }
    ],
    fields: [
      { key: 'workDate', label: 'Ngày làm việc *', type: 'date', required: true, default: new Date().toISOString().slice(0, 10) },
      { key: 'dealerCode', label: 'Chi nhánh', default: 'VN001' },
      { key: 'engineerCode', label: 'Mã KTV *', required: true },
      { key: 'engineerName', label: 'Họ tên KTV *', required: true },
      { key: 'shiftCode', label: 'Ca làm việc', type: 'select', options: ['Hành chính', 'Sáng', 'Chiều', 'Tăng ca'], default: 'Hành chính' },
      { key: 'startTime', label: 'Giờ vào ca', default: '07:30' },
      { key: 'endTime', label: 'Giờ tan ca', default: '17:30' },
      { key: 'breakStart', label: 'Nghỉ trưa từ', default: '12:00' },
      { key: 'breakEnd', label: 'Nghỉ trưa đến', default: '13:00' },
      { key: 'shiftStatus', label: 'Trạng thái ca', type: 'select', options: ['Working', 'AnnualLeave', 'Sick', 'Training'], default: 'Working' },
      { key: 'overrideBayCode', label: 'Khoang ưu tiên' },
      { key: 'note', label: 'Ghi chú' }
    ]
  },
  vehicles: {
    title: 'Hồ sơ Phương tiện, Số khung VIN, Bảo hành & Recall',
    subtitle: 'Quản lý danh mục xe theo Biển số / VIN, số km gần nhất, hạn bảo hành/bảo hiểm & chiến dịch triệu hồi',
    apiList: '/api/v1/masters/customers',
    apiSave: '/api/v1/masters/customers',
    apiDelete: (row) => `/api/v1/masters/customers/${encodeURIComponent(row.customerCode)}`,
    keyField: 'customerCode',
    columns: [
      { key: 'plate', label: 'Biển số', mono: true },
      { key: 'vin', label: 'Số khung VIN', mono: true },
      { key: 'brand', label: 'Hãng xe' },
      { key: 'model', label: 'Dòng xe' },
      { key: 'modelYear', label: 'Đời xe', num: true },
      { key: 'fuelType', label: 'Nhiên liệu' },
      { key: 'odometerLast', label: 'ODO (km)', num: true },
      { key: 'fullName', label: 'Chủ sở hữu' },
      { key: 'activeRecallCode', label: 'Recall mở', mono: true }
    ],
    fields: [
      { key: 'customerCode', label: 'Mã hồ sơ *', required: true, editLocked: true },
      { key: 'plate', label: 'Biển số *', required: true },
      { key: 'vin', label: 'Số khung VIN *', required: true },
      { key: 'brand', label: 'Hãng xe', default: 'Hyundai' },
      { key: 'model', label: 'Dòng xe *', required: true },
      { key: 'modelYear', label: 'Năm sản xuất', type: 'number', default: 2024 },
      { key: 'fuelType', label: 'Nhiên liệu', type: 'select', options: ['Xăng', 'Dầu', 'Hybrid', 'EV'], default: 'Xăng' },
      { key: 'odometerLast', label: 'Số km hiện tại', type: 'number', default: 10000 },
      { key: 'fullName', label: 'Chủ sở hữu *', required: true },
      { key: 'phone', label: 'SĐT chủ xe *', required: true },
      { key: 'activeRecallCode', label: 'Mã Recall đang mở' },
      { key: 'active', label: 'Đang theo dõi', type: 'checkbox', default: true }
    ]
  },
  channels: {
    title: 'Kênh Đặt lịch & Quy tắc SLA Tiếp nhận (Booking Channels)',
    subtitle: 'Cấu hình quy tắc Portal, Zalo Mini App, Hotline, Walk-In, thời gian đặt trước tối thiểu & OTP',
    apiList: '/api/v1/masters/channels',
    apiSave: '/api/v1/masters/channels',
    apiDelete: (row) => `/api/v1/masters/channels/${encodeURIComponent(row.code)}`,
    keyField: 'code',
    columns: [
      { key: 'code', label: 'Mã kênh', mono: true },
      { key: 'name', label: 'Tên kênh đặt lịch' },
      { key: 'channelType', label: 'Loại kênh' },
      { key: 'autoConfirmEnabled', label: 'Tự động xác nhận', render: (v) => (v ? 'Có' : 'Thủ công') },
      { key: 'minLeadTimeMinutes', label: 'Đặt trước tối thiểu (p)', num: true },
      { key: 'maxAdvanceDays', label: 'Đặt trước tối đa (ngày)', num: true },
      { key: 'requirePhoneOtp', label: 'Xác thực OTP', render: (v) => (v ? 'Có' : 'Không') },
      { key: 'active', label: 'Trạng thái', render: (v) => (v ? 'Hoạt động' : 'Tạm tắt') }
    ],
    fields: [
      { key: 'code', label: 'Mã kênh *', required: true, editLocked: true },
      { key: 'name', label: 'Tên kênh *', required: true },
      { key: 'channelType', label: 'Phân loại', type: 'select', options: ['Online', 'Messaging', 'Voice', 'WalkIn'], default: 'Online' },
      { key: 'minLeadTimeMinutes', label: 'Lead time tối thiểu (phút)', type: 'number', default: 120 },
      { key: 'maxAdvanceDays', label: 'Đặt trước tối đa (ngày)', type: 'number', default: 30 },
      { key: 'autoConfirmEnabled', label: 'Cho phép tự xác nhận', type: 'checkbox', default: true },
      { key: 'requirePhoneOtp', label: 'Yêu cầu OTP SĐT', type: 'checkbox', default: false },
      { key: 'active', label: 'Đang kích hoạt', type: 'checkbox', default: true }
    ]
  }
};

export default function MastersPage({ masterKey, onToast, refreshKey }) {
  const cfg = MASTER_CONFIGS[masterKey] || MASTER_CONFIGS.bays;
  const [data, setData] = useState({ items: [], total: 0, page: 1, pageSize: 25, totalPages: 1 });
  const [q, setQ] = useState('');
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);
  const [loading, setLoading] = useState(true);
  const [modalRow, setModalRow] = useState(null); // null = closed, {} = new, {...} = edit
  const [formState, setFormState] = useState({});
  const [isEdit, setIsEdit] = useState(false);

  const prevMasterKeyRef = useRef(masterKey);

  const load = async (overrides = {}) => {
    const effPage = overrides.page !== undefined ? overrides.page : page;
    const effPageSize = overrides.pageSize !== undefined ? overrides.pageSize : pageSize;
    const effQ = overrides.q !== undefined ? overrides.q : q;
    setLoading(true);
    try {
      const qs = new URLSearchParams({ page: String(effPage), pageSize: String(effPageSize), ...(effQ ? { q: effQ } : {}) });
      const res = await api(`${cfg.apiList}?${qs}`);
      setData(res);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') onToast(false, e.message);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    if (prevMasterKeyRef.current !== masterKey) {
      prevMasterKeyRef.current = masterKey;
      setPage(1);
      setQ('');
      setModalRow(null);
      load({ page: 1, q: '' });
      return;
    }
    load();
  }, [masterKey, page, pageSize, refreshKey]);

  const openModal = (row = null) => {
    setIsEdit(!!row);
    const init = {};
    cfg.fields.forEach((f) => {
      if (row && row[f.key] !== undefined && row[f.key] !== null) {
        if (f.type === 'datetime-local') init[f.key] = String(row[f.key]).slice(0, 16);
        else if (f.type === 'date') init[f.key] = String(row[f.key]).slice(0, 10);
        else init[f.key] = row[f.key];
      } else {
        init[f.key] = f.default !== undefined ? f.default : (f.type === 'checkbox' ? false : '');
      }
    });
    setFormState(init);
    setModalRow(row || {});
  };

  const saveForm = async (e) => {
    e.preventDefault();
    try {
      const body = { ...formState };
      cfg.fields.forEach((f) => {
        if (f.type === 'number') body[f.key] = body[f.key] === '' ? 0 : Number(body[f.key]);
      });
      await api(cfg.apiSave, { method: 'POST', body });
      onToast(true, isEdit ? 'Đã cập nhật bản ghi' : 'Đã thêm mới bản ghi');
      setModalRow(null);
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast(false, err.message);
    }
  };

  const deleteRow = async (row) => {
    if (!window.confirm(`Xác nhận xóa bản ghi ${row[cfg.keyField]}?`)) return;
    try {
      await api(cfg.apiDelete(row), { method: 'DELETE' });
      onToast(true, `Đã xóa ${row[cfg.keyField]}`);
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast(false, err.message);
    }
  };

  useVinaPageExport(
    {
      title: cfg.title,
      onExportExcel: () =>
        exportTable(
          'xlsx',
          cfg.title,
          cfg.columns.map((c) => c.label),
          (data.items || []).map((r) => cfg.columns.map((c) => (c.render ? String(c.render(r[c.key], r)) : String(r[c.key] ?? '')))),
          `minibooking-master-${masterKey}`
        ),
      onExportPdf: () =>
        exportTable(
          'pdf',
          cfg.title,
          cfg.columns.map((c) => c.label),
          (data.items || []).map((r) => cfg.columns.map((c) => (c.render ? String(c.render(r[c.key], r)) : String(r[c.key] ?? '')))),
          `minibooking-master-${masterKey}`
        )
    },
    [masterKey, cfg, data.items]
  );

  return (
    <div>
      <div className="card">
        <div className="card-header">
          <div>
            <h3 className="card-title">{cfg.title}</h3>
            <div className="muted">{cfg.subtitle}</div>
          </div>
          <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
            <button type="button" className="btn sm" onClick={() => openModal(null)}>
              <Icon name="plus" size={14} /> Thêm mới
            </button>
          </div>
        </div>

        <div className="filter-bar">
          <div className="f-item" style={{ flex: 2 }}>
            <label>Tìm kiếm nhanh</label>
            <input
              value={q}
              onChange={(e) => setQ(e.target.value)}
              onKeyDown={(e) => { if (e.key === 'Enter') { setPage(1); load({ page: 1 }); } }}
              placeholder="Nhập mã, tên hoặc từ khóa rồi nhấn Enter..."
            />
          </div>
          <button type="button" className="btn sm" onClick={() => { setPage(1); load({ page: 1 }); }}>Tìm kiếm</button>
        </div>

        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                {cfg.columns.map((c) => <th key={c.key}>{c.label}</th>)}
                <th>Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {loading && <tr><td colSpan={cfg.columns.length + 1} className="muted">Đang tải danh mục...</td></tr>}
              {!loading && data.items.length === 0 && <tr><td colSpan={cfg.columns.length + 1} className="muted">Chưa có dữ liệu.</td></tr>}
              {data.items.map((row, idx) => (
                <tr key={row[cfg.keyField] || idx}>
                  {cfg.columns.map((c) => (
                    <td key={c.key} className={`${c.mono ? 'mono' : ''} ${c.num ? 'tnum' : ''}`}>
                      {c.render ? c.render(row[c.key], row) : (row[c.key] ?? '—')}
                    </td>
                  ))}
                  <td>
                    <div style={{ display: 'flex', gap: 4 }}>
                      <button type="button" className="btn xs ghost" onClick={() => openModal(row)}>Sửa</button>
                      <button type="button" className="btn xs danger" onClick={() => deleteRow(row)}>Xóa</button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
          <PaginationBar
            page={data.page}
            pageSize={data.pageSize}
            total={data.total}
            totalPages={data.totalPages}
            onPageChange={setPage}
            onPageSizeChange={(ps) => { setPageSize(ps); setPage(1); }}
          />
        </div>
      </div>

      {cfg.showSkillMatrix && (data.items || []).length > 0 && (
        <div className="card">
          <div className="card-header">
            <div>
              <h3 className="card-title">Ma trận Kỹ năng Kỹ thuật viên (Technician Skill Matrix)</h3>
              <div className="muted">Đối chiếu kỹ năng chuyên môn phục vụ tự động gợi ý &amp; phân bổ khoang dịch vụ</div>
            </div>
          </div>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Mã KTV</th>
                  <th>Họ tên</th>
                  <th>Cấp bậc</th>
                  {SKILL_COLUMNS.map((sk) => <th key={sk} style={{ textAlign: 'center' }}>{sk}</th>)}
                </tr>
              </thead>
              <tbody>
                {data.items.map((eng) => {
                  const tags = `${eng.skill || ''},${eng.skillTags || ''}`.toLowerCase();
                  return (
                    <tr key={eng.code}>
                      <td className="mono"><strong>{eng.code}</strong></td>
                      <td><strong>{eng.name}</strong></td>
                      <td><span className="badge info">{eng.skillLevel}</span></td>
                      {SKILL_COLUMNS.map((sk) => {
                        const has = tags.includes(sk.toLowerCase()) || (sk === 'EV' && tags.includes('ioniq'));
                        return (
                          <td key={sk} style={{ textAlign: 'center' }}>
                            <span className={`skill-dot ${has ? 'yes' : 'no'}`}>{has ? '✓' : '·'}</span>
                          </td>
                        );
                      })}
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {modalRow && (
        <Modal
          title={`${isEdit ? 'Cập nhật' : 'Thêm mới'} · ${cfg.title}`}
          wide
          onClose={() => setModalRow(null)}
          footer={
            <>
              <button type="button" className="btn ghost" onClick={() => setModalRow(null)}>Hủy</button>
              <button type="submit" form="masterCrudForm" className="btn">Lưu dữ liệu</button>
            </>
          }
        >
          <form id="masterCrudForm" onSubmit={saveForm} className="form-grid">
            {cfg.fields.map((f) => {
              if (f.type === 'checkbox') {
                return (
                  <div key={f.key} style={{ display: 'flex', alignItems: 'center', paddingTop: 18 }}>
                    <label style={{ display: 'inline-flex', alignItems: 'center', gap: 6, margin: 0 }}>
                      <input type="checkbox" checked={!!formState[f.key]} onChange={(e) => setFormState({ ...formState, [f.key]: e.target.checked })} />
                      {f.label}
                    </label>
                  </div>
                );
              }
              if (f.type === 'select') {
                return (
                  <div key={f.key}>
                    <label>{f.label}</label>
                    <select value={formState[f.key] || ''} onChange={(e) => setFormState({ ...formState, [f.key]: e.target.value })}>
                      {f.options.map((op) => <option key={op} value={op}>{op}</option>)}
                    </select>
                  </div>
                );
              }
              return (
                <div key={f.key}>
                  <label>{f.label}</label>
                  <input
                    type={f.type || 'text'}
                    step={f.step ?? (f.type === 'number' ? 'any' : undefined)}
                    required={!!f.required}
                    disabled={isEdit && !!f.editLocked}
                    value={formState[f.key] ?? ''}
                    onChange={(e) => setFormState({ ...formState, [f.key]: e.target.value })}
                  />
                </div>
              );
            })}
          </form>
        </Modal>
      )}
    </div>
  );
}
