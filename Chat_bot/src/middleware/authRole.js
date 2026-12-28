import crypto from 'crypto';

const VALID_ROLES = new Set(['ADMIN', 'BRANCH_MANAGER', 'STAFF', 'CUSTOMER']);

export function normalizeRole(rawRole) {
  const r = String(rawRole || '').trim().toUpperCase();
  if (r === 'ADMIN' || r === 'SUPERADMIN') return 'ADMIN';
  if (r === 'BRANCH_MANAGER' || r === 'MANAGER' || r === 'BRANCHMANAGER') return 'BRANCH_MANAGER';
  if (r === 'STAFF' || r === 'RECEPTIONIST' || r === 'CASHIER') return 'STAFF';
  return 'CUSTOMER';
}

function base64UrlDecode(str) {
  const padded = str.replace(/-/g, '+').replace(/_/g, '/').padEnd(Math.ceil(str.length / 4) * 4, '=');
  return Buffer.from(padded, 'base64');
}

function verifyHs256Jwt(token, secret) {
  if (!token || !secret) return null;
  const parts = token.split('.');
  if (parts.length !== 3) return null;

  const [headerB64, payloadB64, sigB64] = parts;
  const expectedSig = crypto
    .createHmac('sha256', Buffer.from(secret, 'utf8'))
    .update(`${headerB64}.${payloadB64}`)
    .digest();
  const actualSig = base64UrlDecode(sigB64);

  if (expectedSig.length !== actualSig.length || !crypto.timingSafeEqual(expectedSig, actualSig)) {
    return null;
  }

  const payload = JSON.parse(base64UrlDecode(payloadB64).toString('utf8'));
  const nowSec = Math.floor(Date.now() / 1000);
  if (payload.exp && nowSec > Number(payload.exp)) {
    return null;
  }
  return payload;
}

/**
 * Xác thực danh tính & Role thật từ JWT Token (không bao giờ tin role từ req.body).
 * Nếu thiếu JWT_SECRET_KEY trong .env hoặc token không hợp lệ -> mặc định quyền thấp nhất là CUSTOMER.
 */
export function resolveUserContext(req) {
  const authHeader = req.headers?.authorization || '';
  const token = authHeader.startsWith('Bearer ') ? authHeader.slice(7).trim() : '';
  const envSecret = (process.env.JWT_SECRET_KEY || '').trim();
  const secret = envSecret && envSecret !== 'your_jwt_secret_key_matching_webapi'
    ? envSecret
    : '';

  if (token && !secret) {
    console.warn('[authRole] Thiếu JWT_SECRET_KEY trong .env nên không thể xác thực JWT -> tạm hạ quyền về CUSTOMER.');
  }

  if (token && secret) {
    try {
      const payload = verifyHs256Jwt(token, secret);
      if (payload) {
        const rawRole =
          payload.role ||
          payload['http://schemas.microsoft.com/ws/2008/06/identity/claims/role'] ||
          'CUSTOMER';
        const role = normalizeRole(rawRole);
        const branchId = Number(payload.branch_id || 1) || 1;
        const userId = Number(
          payload.nameid ||
          payload.sub ||
          payload['http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier'] ||
          0
        ) || null;

        return {
          role: VALID_ROLES.has(role) ? role : 'CUSTOMER',
          branchId,
          userId,
          authenticated: true,
          source: 'JWT',
        };
      }
      console.warn('[authRole] JWT không hợp lệ hoặc sai JWT_SECRET_KEY (lưu ý đặt trong dấu ngoặc kép nếu key có ký tự #) -> hạ quyền về CUSTOMER.');
    } catch {
      console.warn('[authRole] Lỗi khi giải mã JWT -> hạ quyền về CUSTOMER.');
    }
  }

  return {
    role: 'CUSTOMER',
    branchId: 1,
    userId: null,
    authenticated: false,
    source: 'GUEST_DEFAULT',
  };
}
