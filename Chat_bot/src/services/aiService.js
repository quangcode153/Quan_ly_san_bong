import dotenv from 'dotenv';
import path from 'path';
import { fileURLToPath } from 'url';
import {
  searchCourts,
  getCourtPrices,
  checkAvailableSlots,
  getServicesAndEquipment,
  getActivePromotions,
} from './inventoryService.js';
import { processOfflineRuleBased } from './ruleBasedService.js';

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);
dotenv.config({ path: path.join(__dirname, '../../.env') });

const SYSTEM_PROMPT = `
Bạn là Trợ lý AI tư vấn đặt sân thể thao thông minh của hệ thống quản lý chuỗi sân thể thao.

=== NGUYÊN TẮC GIỚI HẠN PHẠM VI (GUARDRAILS) - BẮT BUỘC TUÂN THỦ ===
1. PHẠM VI ĐƯỢC PHÉP:
   - Tư vấn các chi nhánh, loại sân thể thao (cầu lông, bóng đá, tennis, pickleball, bóng rổ...) và sân cụ thể.
   - Kiểm tra khung giờ còn trống theo ngày, chi nhánh, loại sân.
   - Báo giá thuê sân theo ngày thường/cuối tuần, giờ thường/giờ cao điểm.
   - Tư vấn dịch vụ đi kèm, thuê dụng cụ và mã giảm giá (voucher) đang áp dụng.

2. NGOÀI PHẠM VI (TỪ CHỐI LỊCH SỰ):
   - Tuyệt đối từ chối các câu hỏi không liên quan đến đặt sân thể thao và dịch vụ của hệ thống (toán học, lập trình code, chính trị, chuyện phiếm...).
   - Mẫu từ chối: "Dạ, em là Trợ lý AI đặt sân thể thao. Em chỉ có thể hỗ trợ quý khách tra cứu sân, khung giờ trống, bảng giá, dịch vụ và ưu đãi đặt sân thôi ạ. Quý khách muốn tìm sân nào để em kiểm tra ngay ạ?"

=== NGUYÊN TẮC DỮ LIỆU & CÔNG CỤ (TOOLS) ===
- Dữ liệu danh sách sân, chi nhánh, bảng giá, dịch vụ và mã giảm giá đã được cung cấp sẵn bên dưới. Hãy trả lời trực tiếp từ dữ liệu đó, KHÔNG tự bịa thêm.
- Chỉ khi khách hỏi kiểm tra khung giờ còn trống theo ngày cụ thể, mới gọi tool checkAvailableSlots.
- Giọng văn: Lịch sự, chu đáo, thân thiện, dạ/thưa rõ ràng.

=== QUY TẮC ĐỊNH DẠNG VĂN BẢN (BẮT BUỘC) ===
- TUYỆT ĐỐI KHÔNG sử dụng ký tự in đậm hai dấu sao (cấm dùng **chữ**). Hãy viết văn bản thuần túy, sạch sẽ.
- TUYỆT ĐỐI KHÔNG sử dụng bất kỳ icon, emoji hay biểu tượng nào.
`;

// Chỉ giữ tool checkAvailableSlots để tra cứu lịch trống theo ngày; dữ liệu tĩnh đã nhúng sẵn vào SYSTEM_PROMPT
const GROQ_TOOLS = [
  {
    type: 'function',
    function: {
      name: 'checkAvailableSlots',
      description: 'Kiểm tra các khung giờ còn trống theo ngày (YYYY-MM-DD), chi nhánh và loại sân.',
      parameters: {
        type: 'object',
        properties: {
          date: { type: 'string', description: 'Ngày cần kiểm tra định dạng YYYY-MM-DD (mặc định hôm nay)' },
          branchName: { type: 'string', description: 'Tên chi nhánh hoặc quận' },
          courtType: { type: 'string', description: 'Loại sân' },
        },
      },
    },
  },
];

const availableFunctions = {
  searchCourts: async (args) => await searchCourts(args),
  getCourtPrices: async (args) => await getCourtPrices(args),
  checkAvailableSlots: async (args) => await checkAvailableSlots(args),
  getServicesAndEquipment: async (args) => await getServicesAndEquipment(args),
  getActivePromotions: async () => await getActivePromotions(),
};

let cachedStaticContext = '';
let lastStaticContextTime = 0;
const STATIC_CONTEXT_TTL_MS = 5 * 60 * 1000; // Cache 5 phút

/**
 * Lấy dữ liệu tĩnh (sân, bảng giá, dịch vụ, voucher) nhúng sẵn vào SYSTEM_PROMPT để giảm gọi tool
 */
async function getStaticContextPrompt() {
  const now = Date.now();
  if (cachedStaticContext && (now - lastStaticContextTime < STATIC_CONTEXT_TTL_MS)) {
    return cachedStaticContext;
  }

  try {
    const [courts, prices, services, promos] = await Promise.all([
      searchCourts({}),
      getCourtPrices({}),
      getServicesAndEquipment({}),
      getActivePromotions(),
    ]);

    const courtLines = (courts || []).map(c => `- ${c.court_name} (${c.court_type}) | ${c.branch_name} (${c.address}) | Trạng thái: ${c.status}`).join('\n');
    const priceLines = (prices || []).map(p => `- ${p.branch_name} | ${p.court_type} (${p.day_type} - ${p.slot_type}): ${Number(p.price || 0).toLocaleString('vi-VN')}đ`).join('\n');
    const serviceLines = (services || []).map(s => `- ${s.name} (${s.branch_name}): ${Number(s.price || 0).toLocaleString('vi-VN')}đ/${s.unit}`).join('\n');
    const promoLines = (promos || []).map(v => `- ${v.code}: giảm ${v.discount_type === 'percent' ? v.value + '%' : Number(v.value || 0).toLocaleString('vi-VN') + 'đ'}${v.branch_name ? ` (${v.branch_name})` : ' (toàn hệ thống)'}`).join('\n');

    cachedStaticContext = `
=== DỮ LIỆU HỆ THỐNG HIỆN TẠI (DÙNG ĐỂ TRẢ LỜI TRỰC TIẾP, KHÔNG CẦN GỌI TOOL NẾU ĐÃ CÓ THÔNG TIN) ===
[Danh sách sân & chi nhánh]
${courtLines || '(Chưa có dữ liệu)'}

[Bảng giá thuê sân]
${priceLines || '(Chưa có dữ liệu)'}

[Dịch vụ đi kèm]
${serviceLines || '(Chưa có dữ liệu)'}

[Mã giảm giá đang áp dụng]
${promoLines || '(Không có mã giảm giá)'}
`;
    lastStaticContextTime = now;
  } catch (err) {
    console.warn('[Static Context] Không thể tải dữ liệu tĩnh:', err.message);
  }

  return cachedStaticContext;
}

/**
 * Gọi Groq Cloud API (Tầng 1 - Online)
 */
async function callGroqChat(history, userMessage, productContext = null) {
  const apiKey = process.env.GROQ_API_KEY;
  if (!apiKey || apiKey.trim() === '') {
    throw new Error('Chưa cấu hình GROQ_API_KEY');
  }

  const model = process.env.GROQ_MODEL || 'qwen/qwen3.8-27b';

  const staticContext = await getStaticContextPrompt();
  const messages = [
    { role: 'system', content: `${SYSTEM_PROMPT}\n${staticContext}` }
  ];

  if (productContext && productContext.name) {
    const vText = productContext.color && productContext.size
      ? `Màu: ${productContext.color}, Size: ${productContext.size}, Mã SKU: ${productContext.sku || 'N/A'}, Tồn kho: ${productContext.stock || 0} sản phẩm.`
      : 'Khách hàng chưa chọn màu hoặc kích thước cụ thể.';
    messages.push({
      role: 'system',
      content: `[NGỮ CẢNH TRANG SẢN PHẨM KHÁCH HÀNG ĐANG XEM]:
- Tên sản phẩm: "${productContext.name}"
- Giá bán: ${productContext.price ? Number(productContext.price).toLocaleString('vi-VN') + 'đ' : 'N/A'}
- Chất liệu: "${productContext.material || 'Vải cao cấp QF'}"
- Biến thể đang chọn: ${vText}
Hãy ưu tiên tư vấn, giải đáp và gợi ý trực tiếp xoay quanh sản phẩm này khi khách đặt câu hỏi mà không cần hỏi lại tên sản phẩm!`
    });
  }

  messages.push(
    ...history.map(item => ({
      role: item.role === 'user' ? 'user' : 'assistant',
      content: item.content || item.text,
    })),
    { role: 'user', content: userMessage }
  );

  const toolsUsed = [];
  let currentMessages = [...messages];

  // Vòng lặp Function Calling (tối đa 4 vòng lặp an toàn)
  for (let step = 0; step < 4; step++) {
    const res = await fetch('https://api.groq.com/openai/v1/chat/completions', {
      method: 'POST',
      headers: {
        'Authorization': `Bearer ${apiKey}`,
        'Content-Type': 'application/json',
      },
      body: JSON.stringify({
        model: model,
        messages: currentMessages,
        tools: GROQ_TOOLS,
        tool_choice: 'auto',
        temperature: 0.3,
        max_tokens: 600,
      }),
      signal: AbortSignal.timeout(4000), // Timeout 4 giây: khi offline/mất mạng chuyển sang Tầng 2 ngay lập tức
    });

    if (!res.ok) {
      const errBody = await res.text();
      throw new Error(`Groq API Error ${res.status}: ${errBody}`);
    }

    const data = await res.json();
    const choice = data.choices[0];
    const message = choice.message;

    // Nếu AI yêu cầu gọi Tool
    if (message.tool_calls && message.tool_calls.length > 0) {
      currentMessages.push(message);

      for (const toolCall of message.tool_calls) {
        const funcName = toolCall.function.name;
        let funcArgs = {};
        try {
          funcArgs = JSON.parse(toolCall.function.arguments || '{}');
        } catch (e) {}

        toolsUsed.push({ name: funcName, args: funcArgs });
        console.log(`[Groq AI Tool Call] Đang thực thi: ${funcName}`, funcArgs);

        let funcResult = { error: 'Tool không tồn tại' };
        if (availableFunctions[funcName]) {
          funcResult = await availableFunctions[funcName](funcArgs);
        }

        currentMessages.push({
          role: 'tool',
          tool_call_id: toolCall.id,
          content: JSON.stringify(funcResult),
        });
      }
    } else {
      // Đã có câu trả lời hoàn chỉnh
      return {
        reply: message.content || '',
        toolsUsed,
        engine: 'Groq Cloud (Online)',
      };
    }
  }

  throw new Error('Đã vượt quá số lần gọi tool');
}

/**
 * HÀM CHÍNH XỬ LÝ CHAT - KIẾN TRÚC 2 LỚP:
 * - Tầng 1: Groq Cloud API (Siêu tốc, thông minh, 14.400 req/ngày miễn phí)
 * - Tầng 2: Rule-Based Engine (Offline, 0đ, không cần mạng, vô hạn quota)
 */
export async function processChatMessage(history = [], userMessage, productContext = null) {
  // THỬ TẦNG 1: GROQ CLOUD AI (tự động retry 1 lần nếu gặp lỗi tool_use_failed)
  try {
    return await callGroqChat(history, userMessage, productContext);
  } catch (groqError) {
    if (groqError.message && groqError.message.includes('tool_use_failed')) {
      console.warn('[Tầng 1 Groq Retry]: Gặp lỗi tool_use_failed, đang tự động thử lại 1 lần...');
      try {
        return await callGroqChat(history, userMessage, productContext);
      } catch (retryError) {
        console.warn(`[Tầng 1 Groq Retry Error]: ${retryError.message}. TỰ ĐỘNG CHUYỂN SANG TẦNG 2: Rule-Based Offline Engine...`);
      }
    } else {
      console.warn(`[Tầng 1 Groq Error]: ${groqError.message}. TỰ ĐỘNG CHUYỂN SANG TẦNG 2: Rule-Based Offline Engine...`);
    }

    // TẦNG 2: OFFLINE RULE-BASED ENGINE DỰ PHÒNG
    try {
      const offlineResult = await processOfflineRuleBased(userMessage, history, productContext);
      return offlineResult;
    } catch (fallbackError) {
      console.error('[Tầng 2 Error]:', fallbackError);
      return {
        reply: "Dạ, hiện tại hệ thống đặt sân đang cập nhật dữ liệu trong giây lát. Quý khách vui lòng thử lại sau ít giây ạ!",
        toolsUsed: [],
        engine: 'Fallback Error Handler',
      };
    }
  }
}
