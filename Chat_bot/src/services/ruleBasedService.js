import {
  getBranchInfos,
  searchCourts,
  getCourtPrices,
  getCourtScheduleOverview,
  getServicesAndEquipment,
  getActivePromotions,
  getVietnamNow,
  getVietnamIsoDate,
  isValidIsoDate,
} from './inventoryService.js';
import {
  getRevenueSummary,
  getCounterProductStock,
  getTodayBranchBookings,
  getTopCounterProducts,
  getAuditLogSummary,
} from './analyticsService.js';

function formatPrice(value) {
  return Number(value || 0).toLocaleString('vi-VN') + 'đ';
}

function formatIsoToVn(isoDate) {
  const [y, m, d] = isoDate.split('-');
  return `${d}/${m}/${y}`;
}

function getVietnamDate(offsetDays = 0) {
  return new Date(Date.now() + 7 * 60 * 60 * 1000 + offsetDays * 24 * 60 * 60 * 1000);
}

function getLocalDateWithOffset(offsetDays = 0) {
  return getVietnamIsoDate(offsetDays);
}

function makeDateResult(iso, labelPrefix = '') {
  const todayIso = getLocalDateWithOffset(0);
  const isPastDate = iso < todayIso;
  const vnDate = formatIsoToVn(iso);
  const label = labelPrefix ? `${labelPrefix} (${vnDate})` : `ngày ${vnDate}`;
  return { iso, label, isPastDate };
}

function hasVnWord(text, pattern) {
  const re = new RegExp(`(?:^|[\\s,.;:!?()\\-/])(?:${pattern})(?=$|[\\s,.;:!?()\\-/])`, 'i');
  return re.test(text);
}

function getDiffDays(fromIso, toIso) {
  const [y1, m1, d1] = fromIso.split('-').map(Number);
  const [y2, m2, d2] = toIso.split('-').map(Number);
  return Math.round((Date.UTC(y2, m2 - 1, d2) - Date.UTC(y1, m1 - 1, d1)) / 86400000);
}

export function extractDate(text) {
  if (!text) return null;
  const lower = String(text).toLowerCase().trim();
  const vnToday = getVietnamDate(0);
  const todayIso = getLocalDateWithOffset(0);
  const currentYear = vnToday.getUTCFullYear();
  const currentMonth = vnToday.getUTCMonth() + 1;
  const currentDay = vnToday.getUTCDate();

  // 1. YYYY-MM-DD, YYYY/MM/DD, YYYY.MM.DD (fix input "2026-12-28")
  const isoMatch = lower.match(/(?:^|[\s,.;:!?()])(\d{4})[\/\-.](\d{1,2})[\/\-.](\d{1,2})(?=$|[\s,.;:!?()])/);
  if (isoMatch) {
    const y = isoMatch[1];
    const m = isoMatch[2].padStart(2, '0');
    const d = isoMatch[3].padStart(2, '0');
    const iso = `${y}-${m}-${d}`;
    if (isValidIsoDate(iso)) {
      const diff = getDiffDays(todayIso, iso);
      if (diff === 0) return makeDateResult(iso, 'hôm nay');
      if (diff === 1) return makeDateResult(iso, 'ngày mai');
      if (diff === 2) return makeDateResult(iso, 'ngày kia');
      return makeDateResult(iso);
    }
  }

  // 2. DD/MM/YYYY, DD-MM-YYYY, DD.MM.YYYY
  const fullMatch = lower.match(/(?:^|[\s,.;:!?()])(\d{1,2})[\/\-.](\d{1,2})[\/\-.](\d{4})(?=$|[\s,.;:!?()])/);
  if (fullMatch) {
    const d = fullMatch[1].padStart(2, '0');
    const m = fullMatch[2].padStart(2, '0');
    const y = fullMatch[3];
    const iso = `${y}-${m}-${d}`;
    if (isValidIsoDate(iso)) {
      const diff = getDiffDays(todayIso, iso);
      if (diff === 0) return makeDateResult(iso, 'hôm nay');
      if (diff === 1) return makeDateResult(iso, 'ngày mai');
      if (diff === 2) return makeDateResult(iso, 'ngày kia');
      return makeDateResult(iso);
    }
  }

  // 3. "ngày 28 tháng 12 (năm 2026)" / "28 thg 12"
  const textMonthMatch = lower.match(/(?:ngày\s*)?(\d{1,2})\s*(?:tháng|thg)\s*(\d{1,2})(?:\s*(?:năm\s*)?(\d{4}))?/i);
  if (textMonthMatch) {
    const dayNum = Number(textMonthMatch[1]);
    const monthNum = Number(textMonthMatch[2]);
    let yearNum = textMonthMatch[3] ? Number(textMonthMatch[3]) : currentYear;
    if (!textMonthMatch[3] && monthNum < currentMonth && currentMonth - monthNum >= 6) {
      yearNum = currentYear + 1;
    }
    const iso = `${yearNum}-${String(monthNum).padStart(2, '0')}-${String(dayNum).padStart(2, '0')}`;
    if (isValidIsoDate(iso)) {
      return makeDateResult(iso);
    }
  }

  // 4. DD/MM, DD-MM, DD.MM (tránh bắt nhầm giá tiền hay giờ 14.00)
  const shortMatch = lower.match(/(?:^|[\s,.;:!?()])(\d{1,2})[\/\-](\d{1,2})(?=$|[\s,.;:!?()])/);
  if (shortMatch) {
    const dayNum = Number(shortMatch[1]);
    const monthNum = Number(shortMatch[2]);
    if (dayNum >= 1 && dayNum <= 31 && monthNum >= 1 && monthNum <= 12) {
      let yearNum = currentYear;
      if (monthNum < currentMonth && currentMonth - monthNum >= 6) {
        yearNum = currentYear + 1;
      }
      const iso = `${yearNum}-${String(monthNum).padStart(2, '0')}-${String(dayNum).padStart(2, '0')}`;
      if (isValidIsoDate(iso)) {
        const diff = getDiffDays(todayIso, iso);
        if (diff === 0) return makeDateResult(iso, 'hôm nay');
        if (diff === 1) return makeDateResult(iso, 'ngày mai');
        if (diff === 2) return makeDateResult(iso, 'ngày kia');
        return makeDateResult(iso);
      }
    }
  }

  // 5. "sau N ngày" / "N ngày nữa" / "N hôm nữa"
  const inDaysMatch = lower.match(/(?:sau\s+(\d{1,2})\s*(?:ngày|hôm)|(\d{1,2})\s*(?:ngày|hôm)\s*(?:nữa|tới|sau))/i);
  if (inDaysMatch) {
    const n = Number(inDaysMatch[1] || inDaysMatch[2]);
    if (n >= 0 && n <= 60) {
      const iso = getLocalDateWithOffset(n);
      const label = n === 0 ? 'hôm nay' : n === 1 ? 'ngày mai' : n === 2 ? 'ngày kia' : `${n} ngày nữa`;
      return makeDateResult(iso, label);
    }
  }

  // 6. Ngày quá khứ tương đối: hôm qua (-1), hôm kia (-2)
  if (hasVnWord(lower, 'hôm qua|bữa qua|ngày qua|tối qua|chiều qua|sáng qua')) {
    return makeDateResult(getLocalDateWithOffset(-1), 'hôm qua');
  }
  if (hasVnWord(lower, 'hôm kia|bữa kia')) {
    return makeDateResult(getLocalDateWithOffset(-2), 'hôm kia');
  }

  // 7. Ngày kia / ngày mốt (+2) — kiểm tra TRƯỚC "mai" và "nay"
  if (hasVnWord(lower, 'ngày kia|ngày mốt|bữa mốt|sáng mốt|trưa mốt|chiều mốt|tối mốt|đêm mốt|sáng kia|trưa kia|chiều kia|tối kia|mốt|ngày sau mai|ngày tới kia')) {
    return makeDateResult(getLocalDateWithOffset(2), 'ngày kia');
  }

  // 8. Ngày mai (+1)
  if (hasVnWord(lower, 'ngày mai|bữa mai|sáng mai|trưa mai|chiều mai|tối mai|đêm mai|hôm sau|ngày sau|ngày kế|ngày kế tiếp|ngày hôm sau|mai|tmai')) {
    return makeDateResult(getLocalDateWithOffset(1), 'ngày mai');
  }

  // 9. Hôm nay (0)
  if (hasVnWord(lower, 'hôm nay|bữa nay|ngày nay|sáng nay|trưa nay|chiều nay|tối nay|đêm nay|hnay|hiện tại|bây giờ|lúc này|giờ này|nay')) {
    return makeDateResult(getLocalDateWithOffset(0), 'hôm nay');
  }

  // 10. Thứ trong tuần / cuối tuần (hỗ trợ "tuần này", "tuần sau", "tuần tới")
  const isNextWeek = /(tuần sau|tuần tới)/i.test(lower);
  const isThisWeek = /tuần này/i.test(lower);
  const weekdayMap = [
    { re: /(chủ nhật|chu nhat|(?:^|[\s,.;:!?()])cn(?=$|[\s,.;:!?()]))/i, target: 0, name: 'Chủ nhật' },
    { re: /(thứ 2|thứ hai|thu 2|(?:^|[\s,.;:!?()])t2(?=$|[\s,.;:!?()]))/i, target: 1, name: 'Thứ 2' },
    { re: /(thứ 3|thứ ba|thu 3|(?:^|[\s,.;:!?()])t3(?=$|[\s,.;:!?()]))/i, target: 2, name: 'Thứ 3' },
    { re: /(thứ 4|thứ tư|thu 4|(?:^|[\s,.;:!?()])t4(?=$|[\s,.;:!?()]))/i, target: 3, name: 'Thứ 4' },
    { re: /(thứ 5|thứ năm|thu 5|(?:^|[\s,.;:!?()])t5(?=$|[\s,.;:!?()]))/i, target: 4, name: 'Thứ 5' },
    { re: /(thứ 6|thứ sáu|thu 6|(?:^|[\s,.;:!?()])t6(?=$|[\s,.;:!?()]))/i, target: 5, name: 'Thứ 6' },
    { re: /(thứ 7|thứ bảy|thu 7|cuối tuần|(?:^|[\s,.;:!?()])t7(?=$|[\s,.;:!?()]))/i, target: 6, name: 'Thứ 7' },
  ];
  for (const w of weekdayMap) {
    if (w.re.test(lower)) {
      const todayDow = vnToday.getUTCDay(); // 0 = CN, 1 = T2 ... 6 = T7
      let diff;
      if (isNextWeek) {
        // Quy chuẩn tuần VN bắt đầu từ Thứ 2 (offsetMon = 0..6)
        const todayMonIdx = (todayDow + 6) % 7;
        const targetMonIdx = (w.target + 6) % 7;
        diff = (7 - todayMonIdx) + targetMonIdx;
      } else {
        diff = (w.target - todayDow + 7) % 7;
        if (diff === 0 && !isThisWeek && !/hôm nay/i.test(lower)) {
          diff = /cuối tuần/i.test(lower) ? 0 : 7;
        }
      }
      const iso = getLocalDateWithOffset(diff);
      return makeDateResult(iso, isNextWeek ? `${w.name} tuần sau` : w.name);
    }
  }

  // 11. "ngày 29", "mùng 1", "mồng 2" (chỉ nói ngày trong tháng)
  const dayOnlyMatch = lower.match(/(?:ngày|mùng|mồng)\s*(\d{1,2})(?=$|[\s,.;:!?()])/i);
  if (dayOnlyMatch) {
    const dayNum = Number(dayOnlyMatch[1]);
    if (dayNum >= 1 && dayNum <= 31) {
      let y = currentYear;
      let m = currentMonth;
      if (dayNum < currentDay) {
        m += 1;
        if (m > 12) { m = 1; y += 1; }
      }
      const iso = `${y}-${String(m).padStart(2, '0')}-${String(dayNum).padStart(2, '0')}`;
      if (isValidIsoDate(iso)) {
        return makeDateResult(iso);
      }
    }
  }

  return null;
}

function extractTimeRange(text) {
  // Loại bỏ các chuỗi ngày tháng (YYYY-MM-DD, DD-MM-YYYY, DD-MM) trước khi bắt khung giờ để tránh nhầm "2026-12-15" thành 12h-15h
  const cleaned = String(text || '')
    .replace(/\b\d{4}[\/\-.]\d{1,2}[\/\-.]\d{1,2}\b/g, ' ')
    .replace(/\b\d{1,2}[\/\-.]\d{1,2}[\/\-.]\d{4}\b/g, ' ')
    .replace(/\b\d{1,2}[\/\-]\d{1,2}(?!\s*(?:h|giờ|:))\b/g, ' ');

  // Match "6-9h", "6h-9h", "6h đến 9h", "từ 6 đến 9h", "18h30-20h", "6 giờ - 9 giờ"
  const rangeMatch = cleaned.match(/(?:từ\s*)?(\d{1,2})(h|:00|h\d{2}|\s*giờ)?\s*(-|đến|tới|->)\s*(\d{1,2})(h|:00|h\d{2}|\s*giờ)?/i);
  if (rangeMatch && (rangeMatch[2] || rangeMatch[5] || /đến|tới|->/i.test(rangeMatch[3]) || /từ\s*\d/i.test(rangeMatch[0]))) {
    let startHour = Number(rangeMatch[1]);
    let endHour = Number(rangeMatch[4]);
    if (/(tối|chiều)/i.test(cleaned) && startHour < 12) {
      startHour += 12;
      if (endHour < 12) endHour += 12;
    }
    if (startHour >= 0 && startHour <= 23 && endHour > startHour && endHour <= 24) {
      return { startHour, endHour, label: `khung ${startHour}:00 - ${endHour}:00` };
    }
  }

  // Single hour like "lúc 18h", "19 giờ", "7h sáng"
  const singleMatch = cleaned.match(/(?:lúc|vào|tầm|khoảng)?\s*(\d{1,2})\s*(?:h|giờ)(?=$|[\s,.;:!?()\-a-z])/i);
  if (singleMatch) {
    let hour = Number(singleMatch[1]);
    if (/(tối|chiều)/i.test(cleaned) && hour < 12) hour += 12;
    if (hour >= 0 && hour <= 23) {
      return { startHour: hour, endHour: Math.min(24, hour + 1), label: `khung ${hour}:00 - ${Math.min(24, hour + 1)}:00` };
    }
  }

  if (/buổi sáng|sáng nay|sáng mai|sáng mốt|sáng kia|\bsáng\b/i.test(cleaned)) return { startHour: 6, endHour: 12, label: 'buổi sáng (06:00 - 12:00)' };
  if (/buổi trưa|trưa nay|trưa mai|trưa mốt|trưa kia|\btrưa\b/i.test(cleaned)) return { startHour: 11, endHour: 14, label: 'buổi trưa (11:00 - 14:00)' };
  if (/buổi chiều|chiều nay|chiều mai|chiều mốt|chiều kia|\bchiều\b/i.test(cleaned)) return { startHour: 13, endHour: 18, label: 'buổi chiều (13:00 - 18:00)' };
  if (/buổi tối|tối nay|tối mai|tối mốt|tối kia|đêm nay|đêm mai|\btối\b/i.test(cleaned)) return { startHour: 17, endHour: 23, label: 'buổi tối (17:00 - 23:00)' };

  return null;
}

function extractCourtName(text) {
  const lower = String(text || '').toLowerCase();
  if (hasVnWord(lower, '7a|7-a')) return '7A';
  if (hasVnWord(lower, '7b|7-b')) return '7B';
  if (hasVnWord(lower, '7c|7-c')) return '7-C';
  if (hasVnWord(lower, '5a|5-a')) return '5A';
  if (hasVnWord(lower, '5b|5-b')) return '5-B';
  if (hasVnWord(lower, '5c|5-c')) return '5-C';
  if (/cầu lông\s*số\s*1\b|cầu lông\s*1\b/i.test(lower)) return 'cầu lông số 1';
  if (/cầu lông\s*số\s*2\b|cầu lông\s*2\b/i.test(lower)) return 'cầu lông số 2';
  if (/cầu lông\s*0?3\b/i.test(lower)) return 'Cầu Lông 03';
  if (/q7[\s-]?0?1\b/i.test(lower)) return 'Q7-01';
  if (/vip\s*q7\b/i.test(lower)) return 'VIP Q7';
  if (/pickleball\s*số\s*1\b|pickleball\s*1\b/i.test(lower)) return 'Pickleball số 1';
  if (/pickleball\s*0?2\b/i.test(lower)) return 'Pickleball 02';
  return '';
}

function extractCourtType(text) {
  if (/(bóng đá 7|sân 7|7 người|14 người)/i.test(text)) return '7 người';
  if (/(bóng đá 5|sân 5|5 người|10 người)/i.test(text)) return '5 người';
  if (/(bóng đá|sân đá)/i.test(text)) return 'bóng đá';
  if (/(cầu lông|sân cầu(?!\s*giấy))/i.test(text)) return 'cầu lông';
  if (/(pickleball|pickle|pick)/i.test(text)) return 'Pickleball';
  if (/tennis/i.test(text)) return 'Tennis';
  if (/bóng rổ/i.test(text)) return 'bóng rổ';
  return '';
}

function extractBranchName(text) {
  if (/cầu giấy/i.test(text)) return 'Cầu Giấy';
  if (/đống đa/i.test(text)) return 'Đống Đa';
  if (/(quận 7|\bq7\b)/i.test(text)) return 'Quận 7';
  if (/thủ đức/i.test(text)) return 'Thủ Đức';
  if (/hải châu/i.test(text)) return 'Hải Châu';
  if (/bình thạnh/i.test(text)) return 'Bình Thạnh';
  return '';
}

function extractContextWithHistory(currentText, history = []) {
  let dateInfo = extractDate(currentText);
  let timeRange = extractTimeRange(currentText);
  const currentCourtName = extractCourtName(currentText);
  const currentCourtType = extractCourtType(currentText);
  const currentBranchName = extractBranchName(currentText);
  let courtName = currentCourtName;
  let courtType = currentCourtType;
  let branchName = currentBranchName;

  const userTurns = (history || [])
    .filter(h => (h.role || '').toLowerCase() === 'user')
    .map(h => String(h.content || h.text || '').toLowerCase())
    .reverse();

  // Nếu người dùng đổi sang loại sân mới (vd: "sân pick còn trống ko", "sân cầu còn trống ko") mà KHÔNG nêu chi nhánh,
  // KHÔNG tự động kéo lại chi nhánh cũ (như Cầu Giấy) để đảm bảo hiển thị đầy đủ các chi nhánh đang hoạt động.
  const switchedCourtType = Boolean(currentCourtType) && !currentCourtName;
  const shouldKeepBranchFromHistory = !switchedCourtType && !currentCourtName;

  for (const prev of userTurns.slice(0, 4)) {
    if (!dateInfo) dateInfo = extractDate(prev);
    if (!timeRange) timeRange = extractTimeRange(prev);
    if (!courtName && !switchedCourtType) courtName = extractCourtName(prev);
    if (!courtType) courtType = extractCourtType(prev);
    if (!branchName && shouldKeepBranchFromHistory) branchName = extractBranchName(prev);
  }

  return { dateInfo, timeRange, courtName, courtType, branchName };
}

function getAppGuideByRole(role) {
  if (role === 'ADMIN' || role === 'BRANCH_MANAGER') {
    return 'Hướng dẫn sử dụng các tính năng Quản trị & Vận hành trên SportChain VN:\n1. Tổng quan & Thống kê: Xem tỷ lệ lấp đầy sân, doanh thu trong ngày và biểu đồ dòng tiền sản phẩm quầy.\n2. Sơ đồ sân trực quan: Bấm vào ô sân để Tạo đơn đặt hộ khách, Check-in, Thêm nước/dụng cụ, Đổi sân, Hủy đơn hoặc Tất toán (Checkout) & xuất hóa đơn.\n3. Quản lý đặt sân: Tìm kiếm, lọc toàn bộ đơn đặt sân và xử lý hoàn cọc 3 mốc.\n4. Mua đồ & Dụng cụ: Bán lẻ trực tiếp tại quầy và quản lý tồn kho sản phẩm.\n5. Cài đặt & Chi nhánh: Quản lý chi nhánh, sân (bật/tắt bảo trì), bảng giá, dịch vụ, tài khoản nhân sự và Nhật ký hệ thống (Audit Log).';
  }
  if (role === 'STAFF') {
    return 'Hướng dẫn sử dụng các tính năng Quầy Lễ tân / Thu ngân (POS) trên SportChain VN:\n1. Sơ đồ sân trực quan: Theo dõi trạng thái ca theo thời gian thực (Trống, Chờ cọc, Đã cọc, Đang đá, Bảo trì).\n2. Thao tác POS trên từng đơn: Bấm vào ca sân để Check-in (quét QR vé hoặc mã đơn), Thêm nước uống/dụng cụ, Đổi sân, Hủy đơn hoặc Tất toán Checkout & in hóa đơn.\n3. Mua đồ & Dụng cụ: Bán lẻ nước uống, thực phẩm, dụng cụ cho khách vãng lai.\n4. Quản lý đặt sân: Tra cứu nhanh đơn đặt sân trong ngày của chi nhánh.';
  }
  return 'Hướng dẫn sử dụng các tính năng đặt sân trên ứng dụng SportChain VN:\n1. Đặt sân trực tuyến (Menu bên trái):\n   - Chọn Ngày chơi, lọc Loại sân hoặc tìm tên sân.\n   - Bấm vào ô màu xanh "Trống" ở khung giờ muốn chơi.\n   - Xác nhận tạo đơn (giữ chỗ 15 phút) và thanh toán cọc 30% qua VietQR/MoMo hoặc tại quầy.\n2. Lịch sử đặt sân:\n   - Xem danh sách đơn đã đặt, lấy Mã QR vé để lễ tân quét check-in khi đến sân.\n   - Thao tác Đổi sân hoặc Hủy đơn (hoàn cọc: >=24h hoàn 100%, 12-24h hoàn 50%, <12h không hoàn).\n3. Mua đồ & Dụng cụ:\n   - Đặt mua nước uống, thực phẩm, thuê vợt/bóng trực tiếp tại quầy.\n4. Trợ lý AI (góc dưới bên phải):\n   - Hỏi nhanh sân trống theo ngày/giờ, bảng giá, giờ mở cửa hoặc chính sách hoàn cọc.';
}

function getHelpReplyByRole(role) {
  if (role === 'ADMIN') {
    return 'Dạ, với quyền Admin toàn hệ thống, em có thể hỗ trợ anh/chị tra cứu:\n- Báo cáo doanh thu hôm nay và tháng này\n- Thống kê sản phẩm quầy bán chạy nhất\n- Tồn kho sản phẩm quầy và danh sách đơn đặt sân hôm nay\n- Nhật ký kiểm toán hệ thống (Audit Log)\n- Lịch sân trống theo ngày/giờ/chi nhánh, bảng giá và mã giảm giá';
  }
  if (role === 'BRANCH_MANAGER') {
    return 'Dạ, với quyền Quản lý chi nhánh, em có thể hỗ trợ anh/chị tra cứu:\n- Doanh thu hôm nay và tháng này tại chi nhánh\n- Sản phẩm quầy bán chạy nhất & tồn kho quầy\n- Danh sách đơn đặt sân hôm nay tại chi nhánh\n- Lịch sân trống, bảng giá và mã giảm giá';
  }
  if (role === 'STAFF') {
    return 'Dạ, em có thể hỗ trợ quầy lễ tân tra cứu:\n- Danh sách đơn đặt sân hôm nay tại chi nhánh\n- Tồn kho nước uống, thực phẩm và dụng cụ tại quầy\n- Lịch sân trống, bảng giá và chính sách hoàn cọc';
  }
  return 'Dạ, em là Trợ lý AI đặt sân thể thao SportChain VN. Quý khách có thể hỏi về sân trống (kèm ngày, giờ, loại sân, chi nhánh), bảng giá thuê sân, đồ uống/dụng cụ tại quầy, mã giảm giá hoặc chính sách hủy ca hoàn cọc ạ.';
}

/**
 * Tầng 2: Rule-Based Offline Engine dự phòng — hiểu ngữ cảnh đa lượt và tuân thủ phân quyền Role
 */
export async function processOfflineRuleBased(userMessage = '', history = [], productContext = null, userContext = { role: 'CUSTOMER', branchId: 1 }) {
  const text = (userMessage || '').toLowerCase().trim();
  const role = userContext?.role || 'CUSTOMER';
  const scopedBranchId = role === 'BRANCH_MANAGER' ? Number(userContext?.branchId || 1) : null;
  const toolsUsed = [];

  if (!text) {
    return {
      reply: getHelpReplyByRole(role),
      toolsUsed,
      engine: 'Rule-Based Offline',
    };
  }

  // -1. Chặn câu hỏi ngoài phạm vi thể thao / hệ thống (tránh dính từ "hôm nay" trong "thời tiết hôm nay")
  if (/(thời tiết|viết code|lập trình|python|javascript|c\+\+|giải toán|phương trình|chứng khoán|giá vàng|xổ số|tử vi|dịch tiếng)/i.test(text)) {
    return {
      reply: 'Dạ, em là Trợ lý AI của hệ thống quản lý sân thể thao SportChain VN nên chỉ hỗ trợ tra cứu lịch sân trống, bảng giá, dịch vụ quầy và nghiệp vụ đặt sân thôi ạ.',
      toolsUsed,
      engine: 'Rule-Based Offline',
    };
  }

  // -0.5. Cảm ơn / Tạm biệt
  if (/^(cảm ơn|cám ơn|thank|thanks|ok bạn|tạm biệt|bye)/i.test(text)) {
    return {
      reply: 'Dạ, không có gì ạ! Nếu cần tra cứu thêm lịch sân, bảng giá hay dịch vụ tại quầy, quý khách cứ nhắn cho em nhé.',
      toolsUsed,
      engine: 'Rule-Based Offline',
    };
  }

  // 0a. Audit Log (Chỉ ADMIN)
  if (/(audit|nhật ký|log hệ thống|kiểm toán)/i.test(text)) {
    if (role !== 'ADMIN') {
      return {
        reply: 'Dạ, nhật ký kiểm toán hệ thống (Audit Log) chỉ dành cho tài khoản Admin toàn hệ thống ạ.',
        toolsUsed,
        engine: 'Rule-Based Offline (RBAC Guard)',
      };
    }

    const logs = await getAuditLogSummary(userContext);
    toolsUsed.push('getAuditLogSummary');
    if (!logs || logs.length === 0) {
      return {
        reply: 'Hiện chưa có bản ghi nhật ký hệ thống nào.',
        toolsUsed,
        engine: 'Rule-Based Offline',
      };
    }
    const lines = logs.slice(0, 8).map(l => `- [${l.action}] ${l.entity_name}#${l.entity_id} bởi ${l.performer_name || 'Hệ thống'}`);
    return {
      reply: `10 hoạt động hệ thống gần nhất (Audit Log):\n${lines.join('\n')}`,
      toolsUsed,
      engine: 'Rule-Based Offline',
    };
  }

  // 0b. Doanh thu / Lợi nhuận (ADMIN & BRANCH_MANAGER)
  if (/(doanh thu|doanh số|lợi nhuận|tổng thu|báo cáo tài chính)/i.test(text)) {
    if (role !== 'ADMIN' && role !== 'BRANCH_MANAGER') {
      return {
        reply: 'Dạ, số liệu doanh thu và báo cáo tài chính thuộc phạm vi Quản lý/Admin. Tài khoản hiện tại không có quyền truy cập thông tin này ạ.',
        toolsUsed,
        engine: 'Rule-Based Offline (RBAC Guard)',
      };
    }

    const fmtRevBlock = (rows, heading) => {
      if (!rows || rows.length === 0) return `${heading}:\n- Chưa phát sinh hóa đơn (0đ).`;
      const lines = rows.map(r => `- ${r.branch_name}: ${r.total_invoices} hóa đơn | Sân: ${formatPrice(r.total_court_fee)} | Thực phẩm/Dụng cụ: ${formatPrice(r.total_supplement_amount)} | Tổng: ${formatPrice(r.total_revenue)}`);
      const sumInv = rows.reduce((s, r) => s + Number(r.total_invoices || 0), 0);
      const sumCourt = rows.reduce((s, r) => s + Number(r.total_court_fee || 0), 0);
      const sumSupp = rows.reduce((s, r) => s + Number(r.total_supplement_amount || 0), 0);
      const sumRev = rows.reduce((s, r) => s + Number(r.total_revenue || 0), 0);
      const totalLine = rows.length > 1
        ? `\n=> TỔNG TOÀN HỆ THỐNG: ${sumInv} hóa đơn | Sân: ${formatPrice(sumCourt)} | Quầy: ${formatPrice(sumSupp)} | Tổng: ${formatPrice(sumRev)}`
        : '';
      return `${heading}:\n${lines.join('\n')}${totalLine}`;
    };

    const vn = getVietnamDate(0);
    const vnYear = vn.getUTCFullYear();
    const vnMonth = vn.getUTCMonth() + 1;
    const vnQuarter = Math.floor((vnMonth - 1) / 3) + 1;
    const yearMatch = text.match(/\bnăm\s*(\d{4})\b/i);
    const explicitYear = yearMatch ? Number(yearMatch[1]) : null;

    // Tránh câu phủ định kiểu "doanh thu 1 quý chứ ko phải hôm nay" bị bắt nhầm thành "hôm nay và tháng"
    const cleanRevText = text.replace(/(?:chứ|không|ko|k)\s*(?:phải|lấy|xem)\s*(?:hôm nay|hôm nya|ngày|tháng|quý|năm)/gi, '');
    const askBoth = /(hôm nay.*tháng|tháng.*hôm nay|hôm nay và tháng)/i.test(cleanRevText);
    if (askBoth) {
      const [rowsToday, rowsMonth] = await Promise.all([
        getRevenueSummary(userContext, { period: 'today' }),
        getRevenueSummary(userContext, { period: 'month' }),
      ]);
      toolsUsed.push('getRevenueSummary');
      return {
        reply: `Báo cáo doanh thu:\n\n${fmtRevBlock(rowsToday, '1. Hôm nay')}\n\n${fmtRevBlock(rowsMonth, `2. Tháng ${vnMonth}/${vnYear}`)}`,
        toolsUsed,
        engine: 'Rule-Based Offline',
      };
    }

    let req = { period: 'today' };
    let label = 'hôm nay';

    const qMatch = cleanRevText.match(/\bquý\s*([1-4])\b/i);
    const mMatch = cleanRevText.match(/\btháng\s*(\d{1,2})\b/i);

    if (qMatch) {
      const q = Number(qMatch[1]);
      const y = explicitYear || vnYear;
      req = { period: 'quarter', quarter: q, year: y };
      label = `Quý ${q}/${y}`;
    } else if (/quý trước/i.test(cleanRevText)) {
      const lq = vnQuarter === 1 ? 4 : vnQuarter - 1;
      const ly = vnQuarter === 1 ? vnYear - 1 : vnYear;
      req = { period: 'last_quarter' };
      label = `Quý trước (Quý ${lq}/${ly})`;
    } else if (/(quý|1 quý|theo quý)/i.test(cleanRevText)) {
      const y = explicitYear || vnYear;
      req = { period: 'quarter', quarter: vnQuarter, year: y };
      label = `Quý ${vnQuarter}/${y}`;
    } else if (/năm ngoái/i.test(cleanRevText)) {
      req = { period: 'year', year: vnYear - 1 };
      label = `năm ${vnYear - 1}`;
    } else if (/(cả năm|năm nay|theo năm|1 năm|\bnăm\s*\d{4})/i.test(cleanRevText)) {
      const y = explicitYear || vnYear;
      req = { period: 'year', year: y };
      label = `năm ${y}`;
    } else if (/tháng trước/i.test(cleanRevText)) {
      const lm = vnMonth === 1 ? 12 : vnMonth - 1;
      const ly = vnMonth === 1 ? vnYear - 1 : vnYear;
      req = { period: 'last_month' };
      label = `tháng trước (Tháng ${lm}/${ly})`;
    } else if (mMatch && Number(mMatch[1]) >= 1 && Number(mMatch[1]) <= 12) {
      const m = Number(mMatch[1]);
      const y = explicitYear || vnYear;
      req = { period: 'month', month: m, year: y };
      label = `Tháng ${m}/${y}`;
    } else if (/(tháng|month)/i.test(cleanRevText)) {
      const y = explicitYear || vnYear;
      req = { period: 'month', month: vnMonth, year: y };
      label = `Tháng ${vnMonth}/${y}`;
    } else if (/(tuần này|1 tuần|theo tuần|\btuần\b)/i.test(cleanRevText)) {
      req = { period: 'week' };
      label = 'tuần này';
    } else if (/hôm qua/i.test(cleanRevText)) {
      req = { period: 'yesterday' };
      label = 'hôm qua';
    } else if (/(toàn bộ|tất cả|từ trước đến nay|toàn thời gian)/i.test(cleanRevText)) {
      req = { period: 'all' };
      label = 'toàn thời gian';
    }

    const rows = await getRevenueSummary(userContext, req);
    toolsUsed.push('getRevenueSummary');
    return {
      reply: fmtRevBlock(rows, `Báo cáo doanh thu ${label}`),
      toolsUsed,
      engine: 'Rule-Based Offline',
    };
  }

  // 0c. Sản phẩm quầy bán chạy nhất (ADMIN & BRANCH_MANAGER)
  if (/(bán chạy|top sản phẩm|top món|sản phẩm.*chạy|món.*chạy)/i.test(text)) {
    if (role !== 'ADMIN' && role !== 'BRANCH_MANAGER') {
      return {
        reply: 'Dạ, thống kê doanh số sản phẩm bán chạy thuộc phạm vi Quản lý/Admin. Quý khách có thể hỏi danh mục và giá các món đang bán tại quầy ạ.',
        toolsUsed,
        engine: 'Rule-Based Offline (RBAC Guard)',
      };
    }

    const topProducts = await getTopCounterProducts(userContext);
    toolsUsed.push('getTopCounterProducts');
    if (!topProducts || topProducts.length === 0) {
      return {
        reply: 'Hiện chưa có dữ liệu hóa đơn bán sản phẩm quầy để xếp hạng.',
        toolsUsed,
        engine: 'Rule-Based Offline',
      };
    }
    const lines = topProducts.slice(0, 8).map((p, idx) =>
      `${idx + 1}. ${p.product_name}: đã bán ${p.total_sold_qty} | Doanh thu: ${formatPrice(p.total_sales_amount)}`
    );
    return {
      reply: `Top sản phẩm quầy bán chạy nhất:\n${lines.join('\n')}`,
      toolsUsed,
      engine: 'Rule-Based Offline',
    };
  }

  // 0d. Kiểm tra tồn kho &/hoặc đơn đặt sân hôm nay (chỉ Staff/Manager/Admin)
  const askStock = /(tồn kho|còn bao nhiêu|sắp hết hàng)/i.test(text);
  const askTodayBookings = /(ca check-in|đơn hôm nay|lịch đặt hôm nay|đơn đặt sân hôm nay)/i.test(text);

  if (askStock || (askTodayBookings && role !== 'CUSTOMER')) {
    if (askStock && role === 'CUSTOMER') {
      return {
        reply: 'Dạ, thông tin tồn kho chi tiết là dữ liệu nội bộ. Quý khách chỉ cần cho em biết món muốn mua tại quầy để em báo giá niêm yết ạ.',
        toolsUsed,
        engine: 'Rule-Based Offline (RBAC Guard)',
      };
    }

    const sections = [];
    if (askStock) {
      const stock = await getCounterProductStock(userContext, {});
      toolsUsed.push('getCounterProductStock');
      const stockLines = (stock || []).slice(0, 8).map(s => `- ${s.name} (${s.branch_name}): còn ${s.stock_qty} ${s.unit} (${formatPrice(s.price)})`);
      sections.push(stockLines.length ? `Tồn kho sản phẩm quầy (ưu tiên số lượng thấp):\n${stockLines.join('\n')}` : 'Chưa có dữ liệu tồn kho quầy.');
    }

    if (askTodayBookings && role !== 'CUSTOMER') {
      const bookings = await getTodayBranchBookings(userContext, {});
      toolsUsed.push('getTodayBranchBookings');
      const bookingLines = (bookings || []).slice(0, 8).map(b => `- [${b.booking_code}] ${b.branch_name} | ${b.start_time}-${b.end_time} | ${b.status} | ${b.customer_name}`);
      sections.push(bookingLines.length ? `Các đơn đặt sân hôm nay:\n${bookingLines.join('\n')}` : 'Hôm nay chưa có đơn đặt sân đang hoạt động.');
    }

    return {
      reply: sections.join('\n\n'),
      toolsUsed,
      engine: 'Rule-Based Offline',
    };
  }

  // 1. Chính sách hủy ca, hoàn cọc, giữ chỗ
  if (/(chính sách|hủy ca|huỷ ca|hoàn cọc|đặt cọc|giữ chỗ|no-show|trễ giờ)/i.test(text)) {
    return {
      reply: 'Chính sách đặt sân & hoàn cọc SportChain VN:\n- Giữ chỗ chờ cọc: 15 phút kể từ lúc tạo đơn.\n- Tỷ lệ đặt cọc mặc định: 30% tổng tiền sân.\n- Hoàn cọc khi hủy đơn:\n  + Hủy trước giờ chơi >= 12 tiếng: Hoàn 100% tiền cọc.\n  + Hủy trước giờ chơi từ 2 đến dưới 12 tiếng: Hoàn 50% tiền cọc.\n  + Hủy dưới 2 tiếng hoặc không đến (No-show quá 15 phút): Không hoàn cọc.',
      toolsUsed,
      engine: 'Rule-Based Offline',
    };
  }

  // 1b. Giờ mở cửa / đóng cửa / hoạt động của chi nhánh
  if (/(mở cửa|đóng cửa|hoạt động|mấy giờ mở|mấy giờ đóng|giờ làm việc)/i.test(text)) {
    const branchName = extractBranchName(text);
    const branches = await getBranchInfos({ branchName, branchId: scopedBranchId });
    toolsUsed.push('getBranchInfos');
    if (!branches || branches.length === 0) {
      return {
        reply: 'Dạ, hệ thống sân SportChain VN thường hoạt động từ 06:00 đến 23:00 hàng ngày ạ.',
        toolsUsed,
        engine: 'Rule-Based Offline',
      };
    }
    const lines = branches.map(b => `- ${b.name}: ${b.open_time} - ${b.close_time} (${b.status === 'Locked' ? 'Đang tạm khóa' : 'Đang hoạt động'})`);
    return {
      reply: `Dạ, khung giờ mở cửa - đóng cửa của các chi nhánh SportChain VN:\n${lines.join('\n')}`,
      toolsUsed,
      engine: 'Rule-Based Offline',
    };
  }

  // 1c. Địa chỉ / số điện thoại / thông tin chi nhánh
  if (/(địa chỉ|ở đâu|chỗ nào|số điện thoại|hotline|liên hệ|danh sách chi nhánh)/i.test(text) && !/(trống|giá|doanh thu)/i.test(text)) {
    const branchName = extractBranchName(text);
    const branches = await getBranchInfos({ branchName, branchId: scopedBranchId });
    toolsUsed.push('getBranchInfos');
    if (!branches || branches.length === 0) {
      return {
        reply: 'Dạ, hiện tại chưa tìm thấy thông tin chi nhánh phù hợp ạ.',
        toolsUsed,
        engine: 'Rule-Based Offline',
      };
    }
    const lines = branches.map(b => `- ${b.name}: ${b.address} | ĐT: ${b.phone || 'Đang cập nhật'} | Giờ: ${b.open_time}-${b.close_time}`);
    return {
      reply: `Dạ, thông tin các chi nhánh SportChain VN:\n${lines.join('\n')}`,
      toolsUsed,
      engine: 'Rule-Based Offline',
    };
  }

  // 1d. Hướng dẫn sử dụng ứng dụng / đặt sân / thanh toán (ưu tiên bắt mọi cách hỏi hướng dẫn)
  const isGeneralGuideIntent = /(hướng dẫn|chỉ tôi|chỉ mình|chỉ cách|bày tôi|không biết|chưa biết|làm sao để|làm thế nào để|làm sao đặt|làm thế nào đặt|sử dụng.*sao|dùng.*sao|dùng như thế nào|các tính năng|mới dùng|cách đặt|đặt như thế nào|đặt ra sao|thanh toán|chuyển khoản|vietqr|momo|tiền mặt)/i.test(text);
  const isSpecificActionOnly = /(đổi sân|chuyển sân|check-in|checkin|mã qr|quét qr|hủy đơn|huỷ đơn)/i.test(text)
    && !/(hướng dẫn sử dụng|các tính năng|đặt sân|không biết|chưa biết)/i.test(text);

  if (isSpecificActionOnly && !/(doanh thu|tồn kho)/i.test(text)) {
    return {
      reply: 'Hướng dẫn thao tác đơn đặt sân tại SportChain VN:\n- Đổi sân / Hủy đơn: Vào mục "Lịch sử đặt sân" (hoặc "Quản lý đặt sân" với lễ tân), chọn đơn cần xử lý và nhấn Đổi sân hoặc Hủy đơn (áp dụng hoàn cọc 3 mốc).\n- Check-in nhận sân: Mở chi tiết đơn để lấy mã QR vé (Ticket QR) hoặc đọc mã đơn cho lễ tân quầy kiểm tra.',
      toolsUsed,
      engine: 'Rule-Based Offline',
    };
  }

  if (isGeneralGuideIntent && !/(doanh thu|tồn kho)/i.test(text)) {
    return {
      reply: getAppGuideByRole(role),
      toolsUsed,
      engine: 'Rule-Based Offline',
    };
  }

  // 1d2. Kiểm tra sân đang bảo trì / chi nhánh tạm khóa
  if (/(bảo trì|tạm khóa|sửa chữa|ngừng hoạt động)/i.test(text)) {
    const branchName = extractBranchName(text);
    const [courts, branches] = await Promise.all([
      searchCourts({ branchName, branchId: scopedBranchId }),
      getBranchInfos({ branchName, branchId: scopedBranchId }),
    ]);
    toolsUsed.push('searchCourts', 'getBranchInfos');
    const maintCourts = (courts || []).filter(c => String(c.status).toLowerCase() === 'maintenance');
    const lockedBranches = (branches || []).filter(b => String(b.status).toLowerCase() === 'locked');

    const parts = [];
    if (lockedBranches.length) {
      parts.push('Chi nhánh đang tạm khóa:\n' + lockedBranches.map(b => `- ${b.name} (${b.address})`).join('\n'));
    }
    if (maintCourts.length) {
      parts.push('Các sân đang bảo trì:\n' + maintCourts.map(c => `- ${c.court_name} (${c.court_type}) | ${c.branch_name}`).join('\n'));
    }
    return {
      reply: parts.length ? parts.join('\n\n') : 'Dạ, hiện tại tất cả chi nhánh và sân đều đang hoạt động bình thường, không có sân nào bảo trì ạ.',
      toolsUsed,
      engine: 'Rule-Based Offline',
    };
  }

  // 1e. Danh mục các loại sân / môn thể thao
  if (/(loại sân|có những sân nào|môn thể thao|có sân gì)/i.test(text) && !/(trống|giá)/i.test(text)) {
    const courts = await searchCourts({ branchName: extractBranchName(text), branchId: scopedBranchId });
    toolsUsed.push('searchCourts');
    const types = [...new Set((courts || []).map(c => c.court_type))];
    return {
      reply: types.length
        ? `Dạ, hệ thống SportChain VN hiện có các loại sân: ${types.join(', ')}. Quý khách muốn kiểm tra giờ trống hoặc bảng giá loại sân nào ạ?`
        : 'Dạ, hệ thống hiện có sân bóng đá 5 người, bóng đá 7 người, cầu lông và Pickleball ạ.',
      toolsUsed,
      engine: 'Rule-Based Offline',
    };
  }

  // 2. Hỏi mã giảm giá / khuyến mãi
  if (/(khuyến mãi|giảm giá|voucher|ưu đãi|mã giảm)/i.test(text)) {
    const promos = await getActivePromotions({ branchId: scopedBranchId });
    toolsUsed.push('getActivePromotions');
    if (!promos || promos.length === 0) {
      return {
        reply: 'Dạ, hiện tại chưa có mã giảm giá nào đang áp dụng ạ.',
        toolsUsed,
        engine: 'Rule-Based Offline',
      };
    }
    const lines = promos.map(p => `- Mã ${p.code}: giảm ${p.discount_type === 'percent' ? p.value + '%' : formatPrice(p.value)}${p.branch_name ? ` (áp dụng tại ${p.branch_name})` : ' (toàn hệ thống)'}`);
    return {
      reply: `Dạ, các mã giảm giá đang có hiệu lực gồm:\n${lines.join('\n')}`,
      toolsUsed,
      engine: 'Rule-Based Offline',
    };
  }

  // 3. Hỏi dịch vụ đi kèm / sản phẩm quầy (tránh bắt nhầm từ "bóng" trong "sân bóng 7A")
  if (/(dịch vụ|nước|nước suối|khăn|trọng tài|dụng cụ|vợt|bóng|quầy|đồ uống|thực phẩm|sản phẩm)/i.test(text)
    && !/(sân bóng|bóng đá|bóng rổ|7a|7b|7c|7-c|5a|5b|5-b|5c|5-c)/i.test(text)) {
    const { branchName } = extractContextWithHistory(text, history);
    const services = await getServicesAndEquipment({ branchName, branchId: scopedBranchId });
    toolsUsed.push('getServicesAndEquipment');
    if (!services || services.length === 0) {
      return {
        reply: 'Dạ, hiện tại chưa có danh sách dịch vụ/sản phẩm quầy trong hệ thống ạ.',
        toolsUsed,
        engine: 'Rule-Based Offline',
      };
    }
    const lines = services.slice(0, 10).map(s =>
      role === 'CUSTOMER'
        ? `- ${s.name} (${s.branch_name}): ${formatPrice(s.price)} / ${s.unit}`
        : `- ${s.name} (${s.branch_name}): ${formatPrice(s.price)} / ${s.unit} (Tồn: ${s.stock_qty ?? 'N/A'})`
    );
    return {
      reply: `Dạ, các sản phẩm & dịch vụ tại quầy gồm:\n${lines.join('\n')}`,
      toolsUsed,
      engine: 'Rule-Based Offline',
    };
  }

  // Trích xuất ngữ cảnh (Ngày, Giờ, Tên sân, Loại sân, Chi nhánh) từ câu hiện tại + lịch sử chat
  const currentDate = extractDate(text);
  const currentTime = extractTimeRange(text);
  const currentCourtName = extractCourtName(text);
  const currentCourt = extractCourtType(text);
  const currentBranch = extractBranchName(text);
  const ctx = extractContextWithHistory(text, history);

  // 3b. Hỏi thông tin tổng quan về một loại sân hoặc chi nhánh (vd: "tôi muốn biết về sân cầu lông")
  const isOverviewIntent = /(muốn biết về|thông tin về|giới thiệu về|chi tiết về|tư vấn về|tìm hiểu về)/i.test(text)
    && !/(trống|giờ|lịch|slot|giá|bao nhiêu|đã đặt|người thuê|quá giờ)/i.test(text)
    && Boolean(currentCourt || currentBranch || currentCourtName);

  if (isOverviewIntent) {
    const [courts, prices] = await Promise.all([
      searchCourts({ keyword: currentCourtName, courtType: currentCourt, branchName: currentBranch, branchId: scopedBranchId }),
      getCourtPrices({ courtName: currentCourtName, courtType: currentCourt, branchName: currentBranch, branchId: scopedBranchId }),
    ]);
    toolsUsed.push('searchCourts', 'getCourtPrices');

    const targetLabel = [
      currentCourtName ? `sân ${currentCourtName}` : (currentCourt ? `sân ${currentCourt}` : ''),
      currentBranch ? `chi nhánh ${currentBranch}` : '',
    ].filter(Boolean).join(' tại ');
    const courtLines = (courts || []).slice(0, 10).map(c =>
      `- ${c.court_name} (${c.court_type}) | ${c.branch_name} (${c.address}) | ${c.status === 'Maintenance' ? 'Đang bảo trì' : 'Đang hoạt động'}`
    );
    const priceLines = (prices || []).slice(0, 8).map(p =>
      `- ${p.branch_name} | ${p.court_type} (${p.day_type} - ${p.slot_type}): ${formatPrice(p.price)}`
    );

    if (courtLines.length === 0 && priceLines.length === 0) {
      return {
        reply: `Dạ, hiện chưa tìm thấy thông tin về ${targetLabel} trong hệ thống ạ.`,
        toolsUsed,
        engine: 'Rule-Based Offline',
      };
    }

    const parts = [`Dạ, thông tin tổng quan về ${targetLabel}:`];
    if (courtLines.length) parts.push(`\nDanh sách sân:\n${courtLines.join('\n')}`);
    if (priceLines.length) parts.push(`\nBảng giá tham khảo:\n${priceLines.join('\n')}`);
    parts.push('\nQuý khách có thể hỏi thêm khung giờ trống theo ngày (vd: "hôm nay còn trống giờ nào?", "tối mai sân 7A?") để em kiểm tra chi tiết ạ.');

    return {
      reply: parts.join('\n'),
      toolsUsed,
      engine: 'Rule-Based Offline',
    };
  }

  // 4. Hỏi giá thuê sân (ưu tiên giữ ngữ cảnh tên sân / loại sân / chi nhánh nếu người dùng hỏi tiếp)
  if (/(giá|bao nhiêu|bảng giá|tiền|phí)/i.test(text)) {
    const prices = await getCourtPrices({
      courtName: ctx.courtName,
      branchName: ctx.branchName,
      courtType: ctx.courtType,
      branchId: scopedBranchId,
    });
    toolsUsed.push('getCourtPrices');
    if (!prices || prices.length === 0) {
      return {
        reply: 'Dạ, hiện tại chưa tìm thấy bảng giá phù hợp với yêu cầu trong hệ thống ạ.',
        toolsUsed,
        engine: 'Rule-Based Offline',
      };
    }
    const lines = prices.slice(0, 10).map(p => `- ${p.branch_name} | ${p.court_type} (${p.day_type} - ${p.slot_type}): ${formatPrice(p.price)}`);
    const filterNote = [ctx.courtName, ctx.courtType, ctx.branchName].filter(Boolean).join(' - ');
    return {
      reply: `Dạ, bảng giá thuê sân${filterNote ? ` (${filterNote})` : ''} hiện tại:\n${lines.join('\n')}`,
      toolsUsed,
      engine: 'Rule-Based Offline',
    };
  }

  // Helper gom nhóm khung giờ theo Chi nhánh | Sân
  const groupSlots = (slots, includeBookingDetail = false) => {
    const grouped = new Map();
    for (const s of slots) {
      const key = `${s.branch_name} | ${s.court_name} (${s.court_type})`;
      if (!grouped.has(key)) grouped.set(key, []);
      if (includeBookingDetail && s.booking_code) {
        const stateVi = s.slot_state === 'Holding' ? 'Chờ cọc' : (s.slot_state === 'InUse' ? 'Đang đá' : 'Đã đặt');
        grouped.get(key).push(`${s.start_time}-${s.end_time} [${stateVi} - ${s.booking_code}${s.customer_name ? `: ${s.customer_name}` : ''}]`);
      } else if (s.slot_state === 'Holding' || s.slot_state === 'InUse' || s.slot_state === 'Booked') {
        const stateVi = s.slot_state === 'Holding' ? 'Chờ cọc' : (s.slot_state === 'InUse' ? 'Đang sử dụng' : 'Đã đặt');
        grouped.get(key).push(`${s.start_time}-${s.end_time} (${stateVi})`);
      } else {
        grouped.get(key).push(`${s.start_time}-${s.end_time}`);
      }
    }
    return Array.from(grouped.entries()).slice(0, 10).map(([key, times]) =>
      `- ${key} (${times.length} ca): ${times.join(', ')}`
    );
  };

  // 5a. Hỏi sân đã có người thuê / đã đặt / đã cọc / đang đá / quá giờ
  const isOccupiedIntent = /(đã đặt|đã có người|có người thuê|người thuê|ai đặt|ai thuê|bị đặt|kín lịch|hết chỗ|đã cọc|chờ cọc|đang đá|đang chơi|đang sử dụng)/i.test(text);
  const isPastIntent = /(quá giờ|qua giờ|đã qua|hết giờ)/i.test(text);

  // 5b. Hỏi giờ trống / đặt sân / hoặc câu hỏi tiếp nối ngữ cảnh (vd: "vậy hôm nay thì sao", "2026-12-28", "ngày mai", "sân pick còn trống ko", "hôm nay sân cầu cò trống ko")
  const isAvailabilityIntent = isOccupiedIntent
    || isPastIntent
    || /(trống|cò\s*trống|giờ|lịch|slot|đặt sân|đặt được|hôm nay|ngày mai|ngày kia|ngày mốt|bữa nay|tối nay|chiều nay|sáng nay|tối mai|chiều mai|sáng mai|thì sao|còn không|thế còn|vậy còn)/i.test(text)
    || Boolean(currentDate || currentTime || currentCourtName || currentCourt || currentBranch);

  if (isAvailabilityIntent) {
    const todayIso = getLocalDateWithOffset(0);
    const effectiveDate = ctx.dateInfo || makeDateResult(todayIso, 'hôm nay');
    const canSeeBookingDetail = role === 'ADMIN' || role === 'BRANCH_MANAGER' || role === 'STAFF';

    const overview = await getCourtScheduleOverview({
      date: effectiveDate.iso,
      branchName: ctx.branchName,
      courtType: ctx.courtType,
      courtName: ctx.courtName,
      branchId: scopedBranchId,
      startHour: ctx.timeRange ? ctx.timeRange.startHour : null,
      endHour: ctx.timeRange ? ctx.timeRange.endHour : null,
      includeCustomerInfo: canSeeBookingDetail,
    });
    toolsUsed.push('getCourtScheduleOverview');

    const descParts = [
      effectiveDate.label,
      ctx.timeRange?.label,
      ctx.courtName ? `sân ${ctx.courtName}` : '',
      ctx.courtType && !ctx.courtName ? `loại ${ctx.courtType}` : '',
      ctx.branchName ? `chi nhánh ${ctx.branchName}` : '',
    ].filter(Boolean);

    // Nếu hỏi ngày đã qua trong quá khứ
    if (overview.isPastDate && !isOccupiedIntent && !isPastIntent) {
      return {
        reply: `Dạ, ${effectiveDate.label} đã qua so với ngày hôm nay (${formatIsoToVn(overview.todayVn)}) nên không thể đặt sân ạ. Quý khách vui lòng chọn từ hôm nay (${formatIsoToVn(overview.todayVn)}) trở đi nhé!`,
        toolsUsed,
        engine: 'Rule-Based Offline',
      };
    }

    // Nếu hỏi đích danh các ca ĐÃ CÓ NGƯỜI THUÊ / ĐANG ĐÁ / CHỜ CỌC
    if (isOccupiedIntent && !/trống/i.test(text)) {
      if (overview.occupied.length === 0) {
        return {
          reply: `Dạ, trong ${descParts.join(', ')} chưa có ca nào bị đặt hoặc chờ cọc ạ.`,
          toolsUsed,
          engine: 'Rule-Based Offline',
        };
      }
      const occLines = groupSlots(overview.occupied, canSeeBookingDetail);
      return {
        reply: `Dạ, các ca đã có người thuê / đang giữ chỗ (${descParts.join(', ')}):\n${occLines.join('\n')}`,
        toolsUsed,
        engine: 'Rule-Based Offline',
      };
    }

    // Nếu hỏi đích danh các ca ĐÃ QUÁ GIỜ
    if (isPastIntent && !/trống/i.test(text)) {
      if (overview.isPastDate) {
        return {
          reply: `Dạ, toàn bộ các ca của ${effectiveDate.label} đều đã quá giờ (hiện tại là ${formatIsoToVn(overview.todayVn)} ${overview.currentTimeVn}).`,
          toolsUsed,
          engine: 'Rule-Based Offline',
        };
      }
      if (overview.past.length === 0) {
        return {
          reply: `Dạ, trong ${descParts.join(', ')} hiện chưa có ca nào bị quá giờ (giờ hiện tại: ${overview.currentTimeVn}).`,
          toolsUsed,
          engine: 'Rule-Based Offline',
        };
      }
      const pastLines = groupSlots(overview.past, false);
      return {
        reply: `Dạ, các ca đã quá giờ tính đến ${overview.currentTimeVn} (${descParts.join(', ')}):\n${pastLines.join('\n')}`,
        toolsUsed,
        engine: 'Rule-Based Offline',
      };
    }

    // Helper gợi ý sân khác còn trống (cùng loại ở chi nhánh khác, hoặc loại sân khác)
    const buildSuggestions = async () => {
      const suggestions = [];
      const currentKeySet = new Set(overview.available.map(s => `${s.branch_name}|${s.court_name}`));
      if (ctx.branchName || ctx.courtName) {
        const sameTypeAll = await getCourtScheduleOverview({
          date: effectiveDate.iso,
          courtType: ctx.courtType,
          branchId: scopedBranchId,
          startHour: ctx.timeRange ? ctx.timeRange.startHour : null,
          endHour: ctx.timeRange ? ctx.timeRange.endHour : null,
          includeCustomerInfo: false,
        });
        const altSameType = new Map();
        for (const s of sameTypeAll.available) {
          const k = `${s.branch_name}|${s.court_name}`;
          if (currentKeySet.has(k)) continue;
          if (!altSameType.has(k)) altSameType.set(k, `${s.branch_name} - ${s.court_name} (${s.court_type})`);
        }
        if (altSameType.size > 0) {
          suggestions.push(`Sân cùng loại khác còn trống:\n${Array.from(altSameType.values()).slice(0, 5).map(v => `- ${v}`).join('\n')}`);
        }
      }
      if (suggestions.length === 0) {
        const allTypesOv = await getCourtScheduleOverview({
          date: effectiveDate.iso,
          branchName: ctx.branchName,
          branchId: scopedBranchId,
          startHour: ctx.timeRange ? ctx.timeRange.startHour : null,
          endHour: ctx.timeRange ? ctx.timeRange.endHour : null,
          includeCustomerInfo: false,
        });
        const altOtherType = new Map();
        for (const s of allTypesOv.available) {
          const k = `${s.branch_name}|${s.court_name}`;
          if (currentKeySet.has(k)) continue;
          if (ctx.courtType && s.court_type.toLowerCase().includes(ctx.courtType.toLowerCase())) continue;
          if (!altOtherType.has(k)) altOtherType.set(k, `${s.branch_name} - ${s.court_name} (${s.court_type})`);
        }
        if (altOtherType.size > 0) {
          suggestions.push(`Gợi ý sân khác cũng đang trống:\n${Array.from(altOtherType.values()).slice(0, 5).map(v => `- ${v}`).join('\n')}`);
        }
      }
      return suggestions.length > 0 ? `\n\n${suggestions.join('\n\n')}` : '';
    };

    // Nếu không còn ca trống nào đặt được -> giải thích RÕ lý do + gợi ý sân khác
    if (overview.available.length === 0) {
      const reasons = [];
      if (overview.past.length > 0) reasons.push(`${overview.past.length} ca đã quá giờ (trước ${overview.currentTimeVn})`);
      if (overview.occupied.length > 0) {
        reasons.push(`${overview.occupied.length} ca đã có người thuê/chờ cọc:\n${groupSlots(overview.occupied, canSeeBookingDetail).join('\n')}`);
      }
      if (overview.maintenance.length > 0) reasons.push(`${overview.maintenance.length} ca đang bảo trì/tạm khóa`);
      const detail = reasons.length > 0 ? `\nChi tiết:\n- ${reasons.join('\n- ')}` : '';
      const suggestionText = await buildSuggestions();
      return {
        reply: `Dạ, hiện không còn khung giờ trống nào đặt được cho ${descParts.join(', ')}.${detail}${suggestionText}\n\nQuý khách muốn chọn sang chi nhánh nào, sân nào hoặc khung giờ khác để em kiểm tra giúp ạ?`,
        toolsUsed,
        engine: 'Rule-Based Offline',
      };
    }

    // Có ca trống: hiển thị TẤT CẢ các sân & chi nhánh còn trống phù hợp (không bị cắt sau 40 dòng đầu)
    const bodyLines = groupSlots(overview.available, false);

    const statusNotes = [];
    if (overview.past.length > 0) statusNotes.push(`${overview.past.length} ca quá giờ (tính đến ${overview.currentTimeVn})`);
    if (overview.occupied.length > 0) statusNotes.push(`${overview.occupied.length} ca đã có người đặt/chờ cọc`);
    if (overview.maintenance.length > 0) statusNotes.push(`${overview.maintenance.length} ca bảo trì/khóa`);
    const noteLine = statusNotes.length > 0
      ? `\n\n(Đã loại trừ: ${statusNotes.join(', ')}.)`
      : '';

    const extraOccupied = (Boolean(ctx.courtName) && overview.occupied.length > 0)
      ? `\n\nCa đã có người thuê:\n${groupSlots(overview.occupied, canSeeBookingDetail).join('\n')}`
      : '';

    const scopeNote = (!ctx.branchName && !ctx.courtName) ? ' (tất cả chi nhánh đang hoạt động)' : '';
    const suggestionText = await buildSuggestions();
    const askBookLine = '\n\nQuý khách muốn đặt sân nào, ở chi nhánh nào và khung giờ mấy giờ ạ? (Em cũng có thể kiểm tra thêm bảng giá hoặc gợi ý loại sân khác nếu quý khách cần!)';

    return {
      reply: `Dạ, các khung giờ còn trống có thể đặt (${descParts.join(', ')})${scopeNote}:\n${bodyLines.join('\n')}${extraOccupied}${noteLine}${suggestionText}${askBookLine}`,
      toolsUsed,
      engine: 'Rule-Based Offline',
    };
  }

  // 6. Chào hỏi / Hướng dẫn sử dụng
  if (/(xin chào|hello|hi|chào|làm được gì|hỗ trợ gì|trợ giúp|help)/i.test(text)) {
    return {
      reply: getHelpReplyByRole(role),
      toolsUsed,
      engine: 'Rule-Based Offline',
    };
  }

  // 7. Mặc định: tìm sân theo từ khóa
  const courts = await searchCourts({ keyword: text, branchId: scopedBranchId });
  toolsUsed.push('searchCourts');
  if (courts && courts.length > 0) {
    const lines = courts.slice(0, 8).map(c => `- ${c.court_name} (${c.court_type}) - ${c.branch_name}, ${c.address}`);
    return {
      reply: `Dạ, hệ thống tìm thấy các sân sau:\n${lines.join('\n')}`,
      toolsUsed,
      engine: 'Rule-Based Offline',
    };
  }

  return {
    reply: getHelpReplyByRole(role),
    toolsUsed,
    engine: 'Rule-Based Offline',
  };
}
