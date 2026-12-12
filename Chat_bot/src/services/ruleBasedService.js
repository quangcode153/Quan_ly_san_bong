import {
  searchCourts,
  getCourtPrices,
  checkAvailableSlots,
  getServicesAndEquipment,
  getActivePromotions,
} from './inventoryService.js';

function formatPrice(value) {
  return Number(value || 0).toLocaleString('vi-VN') + 'đ';
}

/**
 * Tầng 2: Rule-Based Offline Engine dự phòng cho hệ thống đặt sân thể thao
 */
export async function processOfflineRuleBased(userMessage = '', history = [], productContext = null) {
  const text = (userMessage || '').toLowerCase().trim();
  const toolsUsed = [];

  if (!text) {
    return {
      reply: 'Dạ, quý khách cần tìm sân thể thao, kiểm tra giờ trống hay xem bảng giá ạ?',
      toolsUsed,
      engine: 'Rule-Based Offline',
    };
  }

  // 1. Hỏi mã giảm giá / khuyến mãi
  if (/(khuyến mãi|giảm giá|voucher|ưu đãi|mã giảm)/i.test(text)) {
    const promos = await getActivePromotions();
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
    const slots = await checkAvailableSlots({});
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
    const prices = await getCourtPrices({});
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
    const services = await getServicesAndEquipment({});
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
  const courts = await searchCourts({ keyword: text });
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
