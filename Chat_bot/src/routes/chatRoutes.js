import express from 'express';
import { processChatMessage } from '../services/aiService.js';
import {
  searchCourts,
  getCourtPrices,
  checkAvailableSlots,
  getActivePromotions,
} from '../services/inventoryService.js';
import { getDbPool, executeQuery } from '../config/db.js';
import { resolveUserContext } from '../middleware/authRole.js';

const router = express.Router();

/**
 * Endpoint chính: Gửi tin nhắn đến AI Chatbot (phân quyền theo JWT Role)
 */
router.post('/chat', async (req, res) => {
  try {
    const { message, history, productContext } = req.body;
    if (!message || message.trim() === '') {
      return res.status(400).json({ error: 'Nội dung tin nhắn không được để trống.' });
    }

    const userContext = resolveUserContext(req);
    const result = await processChatMessage(history || [], message, productContext, userContext);
    return res.json({
      ...result,
      role: userContext.role,
    });
  } catch (error) {
    console.error('[API /chat] Lỗi:', error);
    return res.status(500).json({
      error: 'Đã xảy ra lỗi khi xử lý tin nhắn.',
      details: error.message,
    });
  }
});

/**
 * Endpoint kiểm tra trạng thái sức khỏe kết nối CSDL SQL Server
 */
router.get('/health', async (req, res) => {
  const hasGroqKey = Boolean(process.env.GROQ_API_KEY && process.env.GROQ_API_KEY !== 'your_groq_api_key_here');
  try {
    const rows = await executeQuery('SELECT DB_NAME() AS currentDb, GETDATE() AS serverTime, COUNT(*) AS totalTables FROM sys.tables');
    if (rows && rows.length > 0) {
      return res.json({
        status: 'OK',
        database: rows[0].currentDb,
        serverTime: rows[0].serverTime,
        totalTables: rows[0].totalTables,
        hasGroqKey,
      });
    }
    return res.json({ status: 'OK', hasGroqKey });
  } catch (error) {
    return res.json({
      status: 'DB_DISCONNECTED',
      message: error.message,
      hasGroqKey,
    });
  }
});

/**
 * Endpoint test trực tiếp dữ liệu tồn kho (không qua AI)
 */
router.get('/test-stock', async (req, res) => {
  try {
    const { date = '', branch = '', type = '' } = req.query;
    const data = await checkAvailableSlots({ date, branchName: branch, courtType: type });
    return res.json(data);
  } catch (error) {
    return res.status(500).json({ error: error.message });
  }
});

export default router;
