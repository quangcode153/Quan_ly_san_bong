import {
  searchCourts,
  getCourtPrices,
  checkAvailableSlots,
  getServicesAndEquipment,
  getActivePromotions,
} from './inventoryService.js';
import {
  getRevenueSummary,
  getCounterProductStock,
  getTodayBranchBookings,
} from './analyticsService.js';

function formatPrice(value) {
  return Number(value || 0).toLocaleString('vi-VN') + 'đ';
}

/**
 * Tầng 2: Rule-Based Offline Engine dự phòng — tuân thủ phân quyền Role giống Tầng 1
 */
export async function processOfflineRuleBased(userMessage = '', history = [], productContext = null, userContext = { role: 'CUSTOMER', branchId: 1 }) {
  const text = (userMessage || '').toLowerCase().trim();
  const role = userContext?.role || 'CUSTOMER';
  const scopedBranchId = role === 'BRANCH_MANAGER' ? Number(userContext?.branchId || 1) : null;
  const toolsUsed = [];

  if (!text) {
    return {
      reply: 'Dạ, quý khách cần tìm sân thể thao, kiểm tra giờ trống hay xem bảng giá ạ?',
      toolsUsed,
      engine: 'Rule-Based Offline',
    };
  }

  // 0. Chặn câu hỏi nhạy cảm (Doanh thu / Lợi nhuận / Audit Log) theo Role
  if (/(doanh thu|doanh số|lợi nhuận|tổng thu|báo cáo tài chính|audit|nhật ký)/i.test(text)) {
    if (role !== 'ADMIN' && role !== 'BRANCH_MANAGER') {
      return {
        reply: 'Dạ, số liệu doanh thu và nhật ký hệ thống thuộc phạm vi Quản lý/Admin. Tài khoản hiện tại không có quyền truy cập thông tin này ạ.',
        toolsUsed,
        engine: 'Rule-Based Offline (RBAC Guard)',
      };
    }

    const period = /(tháng|month)/i.test(text) ? 'month' : 'today';
    const rows = await getRevenueSummary(userContext, { period });
    toolsUsed.push('getRevenueSummary');
    if (!rows || rows.length === 0) {
      return {
        reply: `Chưa có hóa đơn phát sinh trong ${period === 'month' ? 'tháng này' : 'hôm nay'} (0đ).`,
        toolsUsed,
        engine: 'Rule-Based Offline',
      };
    }
    const lines = rows.map(r => `- ${r.branch_name}: ${r.total_invoices} hóa đơn | Sân: ${formatPrice(r.total_court_fee)} | Thực phẩm/Dụng cụ: ${formatPrice(r.total_supplement_amount)} | Tổng: ${formatPrice(r.total_revenue)}`);
    return {
      reply: `Báo cáo doanh thu ${period === 'month' ? 'tháng này' : 'hôm nay'}:\n${lines.join('\n')}`,
      toolsUsed,
      engine: 'Rule-Based Offline',
    };
  }

  // 0b. Kiểm tra tồn kho / ca đặt hôm nay (chỉ Staff/Manager/Admin)
  if (/(tồn kho|còn bao nhiêu|sắp hết hàng)/i.test(text)) {
    if (role === 'CUSTOMER') {
      return {
        reply: 'Dạ, thông tin tồn kho chi tiết là dữ liệu nội bộ. Quý khách chỉ cần cho em biết món muốn mua tại quầy để em báo giá niêm yết ạ.',
        toolsUsed,
        engine: 'Rule-Based Offline (RBAC Guard)',
      };
    }
    const stock = await getCounterProductStock(userContext, {});
    toolsUsed.push('getCounterProductStock');
    const lines = (stock || []).slice(0, 8).map(s => `- ${s.name}: còn ${s.stock_qty} ${s.unit} (${formatPrice(s.price)})`);
    return {
      reply: lines.length ? `Tồn kho sản phẩm quầy hiện tại:\n${lines.join('\n')}` : 'Chưa có dữ liệu tồn kho quầy.',
      toolsUsed,
      engine: 'Rule-Based Offline',
    };
  }

  if (/(ca check-in|đơn hôm nay|lịch đặt hôm nay)/i.test(text) && role !== 'CUSTOMER') {
    const bookings = await getTodayBranchBookings(userContext, {});
    toolsUsed.push('getTodayBranchBookings');
    const lines = (bookings || []).slice(0, 8).map(b => `- [${b.booking_code}] ${b.start_time}-${b.end_time} | ${b.status} | ${b.customer_name}`);
    return {
      reply: lines.length ? `Các đơn đặt sân hôm nay:\n${lines.join('\n')}` : 'Hôm nay chưa có đơn đặt sân đang hoạt động.',
      toolsUsed,
      engine: 'Rule-Based Offline',
    };
  }

  // 1. Hỏi mã giảm giá / khuyến mãi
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

  // 2. Hỏi giờ trống / đặt sân
  if (/(trống|giờ|lịch|slot|đặt sân|hôm nay|ngày mai)/i.test(text)) {
    const slots = await checkAvailableSlots({ branchId: scopedBranchId });
    toolsUsed.push('checkAvailableSlots');
    if (!slots || slots.length === 0) {
      return {
        reply: 'Dạ, hiện tại chưa tìm thấy khung giờ trống phù hợp trong hệ thống ạ.',
        toolsUsed,
        engine: 'Rule-Based Offline',
      };
    }
    const lines = slots.slice(0, 8).map(s => `- ${s.branch_name} | ${s.court_name} (${s.court_type}): ${s.start_time} - ${s.end_time}`);
    return {
      reply: `Dạ, một số khung giờ còn trống hôm nay gồm:\n${lines.join('\n')}`,
      toolsUsed,
      engine: 'Rule-Based Offline',
    };
  }

  // 3. Hỏi giá thuê sân
  if (/(giá|bao nhiêu|bảng giá|tiền|phí)/i.test(text)) {
    const prices = await getCourtPrices({ branchId: scopedBranchId });
    toolsUsed.push('getCourtPrices');
    if (!prices || prices.length === 0) {
      return {
        reply: 'Dạ, hiện tại chưa có dữ liệu bảng giá trong hệ thống ạ.',
        toolsUsed,
        engine: 'Rule-Based Offline',
      };
    }
    const lines = prices.slice(0, 8).map(p => `- ${p.branch_name} | ${p.court_type} (${p.day_type} - ${p.slot_type}): ${formatPrice(p.price)}`);
    return {
      reply: `Dạ, bảng giá thuê sân hiện tại:\n${lines.join('\n')}`,
      toolsUsed,
      engine: 'Rule-Based Offline',
    };
  }

  // 4. Hỏi dịch vụ đi kèm
  if (/(dịch vụ|nước|khăn|trọng tài|dụng cụ|vợt|bóng)/i.test(text)) {
    const services = await getServicesAndEquipment({ branchId: scopedBranchId });
    toolsUsed.push('getServicesAndEquipment');
    if (!services || services.length === 0) {
      return {
        reply: 'Dạ, hiện tại chưa có danh sách dịch vụ đi kèm trong hệ thống ạ.',
        toolsUsed,
        engine: 'Rule-Based Offline',
      };
    }
    const lines = services.slice(0, 8).map(s => `- ${s.name} (${s.branch_name}): ${formatPrice(s.price)} / ${s.unit}`);
    return {
      reply: `Dạ, các dịch vụ đi kèm tại sân gồm:\n${lines.join('\n')}`,
      toolsUsed,
      engine: 'Rule-Based Offline',
    };
  }

  // 5. Mặc định: tìm sân theo từ khóa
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
    reply: 'Dạ, em là Trợ lý AI đặt sân thể thao. Quý khách có thể hỏi về sân trống, bảng giá, dịch vụ hoặc mã giảm giá để em tra cứu ngay ạ.',
    toolsUsed,
    engine: 'Rule-Based Offline',
  };
}
