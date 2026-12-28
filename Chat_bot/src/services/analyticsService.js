import { executeQuery } from '../config/db.js';
import { getVietnamNow, getVietnamIsoDate } from './inventoryService.js';

function assertRole(userContext, allowedRoles) {
  const role = userContext?.role || 'CUSTOMER';
  if (!allowedRoles.includes(role)) {
    const err = new Error(`FORBIDDEN: Vai trò ${role} không có quyền truy cập dữ liệu này.`);
    err.code = 'FORBIDDEN';
    throw err;
  }
}

/**
 * [STAFF, BRANCH_MANAGER, ADMIN] Xem các đơn đặt sân hôm nay tại chi nhánh
 */
export async function getTodayBranchBookings(userContext, { statusFilter = '' } = {}) {
  assertRole(userContext, ['STAFF', 'BRANCH_MANAGER', 'ADMIN']);
  const branchId = Number(userContext.branchId || 1);
  const st = statusFilter.trim();

  const branchClause = userContext.role === 'ADMIN' ? '' : `AND b.branch_id = ${branchId}`;
  const statusClause = st ? `AND b.status = @st` : `AND b.status IN ('Holding', 'Confirmed', 'CheckedIn')`;

  const sql = `
    SELECT TOP 20
      b.code AS booking_code,
      br.name AS branch_name,
      b.status,
      b.payment_status,
      CONVERT(varchar(5), b.start_at, 108) AS start_time,
      CONVERT(varchar(5), b.end_at, 108) AS end_time,
      u.full_name AS customer_name
    FROM bookings b
    INNER JOIN branches br ON b.branch_id = br.id
    INNER JOIN users u ON b.customer_id = u.id
    WHERE b.play_date = CAST(GETDATE() AS date)
      ${branchClause}
      ${statusClause}
    ORDER BY b.start_at ASC
  `;

  return await executeQuery(sql, st ? { st } : {});
}

/**
 * [STAFF, BRANCH_MANAGER, ADMIN] Kiểm tra tồn kho sản phẩm tại quầy (counter_products)
 */
export async function getCounterProductStock(userContext, { keyword = '' } = {}) {
  assertRole(userContext, ['STAFF', 'BRANCH_MANAGER', 'ADMIN']);
  const branchId = Number(userContext.branchId || 1);
  const kw = `%${keyword.trim()}%`;
  const branchClause = userContext.role === 'ADMIN' ? '' : `AND cp.branch_id = ${branchId}`;

  const sql = `
    SELECT TOP 20
      cp.code,
      cp.name,
      cp.category,
      cp.unit,
      cp.price,
      cp.stock_qty,
      br.name AS branch_name
    FROM counter_products cp
    INNER JOIN branches br ON cp.branch_id = br.id
    WHERE cp.deleted_at IS NULL
      AND cp.is_active = 1
      ${branchClause}
      AND (cp.name LIKE @kw OR cp.category LIKE @kw OR cp.code LIKE @kw OR @kw = '%%')
    ORDER BY cp.stock_qty ASC, cp.name ASC
  `;

  return await executeQuery(sql, { kw });
}

/**
 * [BRANCH_MANAGER, ADMIN] Báo cáo doanh thu từ bảng invoices (tiền sân + thực phẩm bổ sung/dụng cụ)
 * Hỗ trợ period: today, yesterday, week, month, last_month, quarter, last_quarter, year, all
 */
export async function getRevenueSummary(
  userContext,
  { period = 'today', targetBranchId = null, year = null, quarter = null, month = null } = {}
) {
  assertRole(userContext, ['BRANCH_MANAGER', 'ADMIN']);

  // BRANCH_MANAGER bị khóa cứng chỉ xem chi nhánh của chính mình
  const effectiveBranchId = userContext.role === 'ADMIN'
    ? (targetBranchId ? Number(targetBranchId) : null)
    : Number(userContext.branchId || 1);

  const vn = getVietnamNow();
  const vnYear = vn.getUTCFullYear();
  const vnMonth = vn.getUTCMonth() + 1;
  const vnQuarter = Math.floor((vnMonth - 1) / 3) + 1;
  const todayIso = getVietnamIsoDate(0);
  const yesterdayIso = getVietnamIsoDate(-1);
  const p = String(period || 'today').toLowerCase().trim();

  const branchClause = effectiveBranchId ? `AND i.branch_id = ${effectiveBranchId}` : '';
  let dateClause = `AND CAST(i.issued_at AS date) = '${todayIso}'`;

  if (p === 'yesterday') {
    dateClause = `AND CAST(i.issued_at AS date) = '${yesterdayIso}'`;
  } else if (p === 'week') {
    const monOffset = (vn.getUTCDay() + 6) % 7;
    const weekStartIso = getVietnamIsoDate(-monOffset);
    dateClause = `AND CAST(i.issued_at AS date) >= '${weekStartIso}' AND CAST(i.issued_at AS date) <= '${todayIso}'`;
  } else if (p === 'last_month') {
    const lm = vnMonth === 1 ? 12 : vnMonth - 1;
    const ly = vnMonth === 1 ? vnYear - 1 : vnYear;
    dateClause = `AND YEAR(i.issued_at) = ${ly} AND MONTH(i.issued_at) = ${lm}`;
  } else if (p === 'month') {
    const m = (month && Number(month) >= 1 && Number(month) <= 12) ? Number(month) : vnMonth;
    const y = (year && Number(year) >= 2000 && Number(year) <= 2100) ? Number(year) : vnYear;
    dateClause = `AND YEAR(i.issued_at) = ${y} AND MONTH(i.issued_at) = ${m}`;
  } else if (p === 'last_quarter') {
    const lq = vnQuarter === 1 ? 4 : vnQuarter - 1;
    const ly = vnQuarter === 1 ? vnYear - 1 : vnYear;
    dateClause = `AND YEAR(i.issued_at) = ${ly} AND DATEPART(QUARTER, i.issued_at) = ${lq}`;
  } else if (p === 'quarter') {
    const q = (quarter && Number(quarter) >= 1 && Number(quarter) <= 4) ? Number(quarter) : vnQuarter;
    const y = (year && Number(year) >= 2000 && Number(year) <= 2100) ? Number(year) : vnYear;
    dateClause = `AND YEAR(i.issued_at) = ${y} AND DATEPART(QUARTER, i.issued_at) = ${q}`;
  } else if (p === 'year') {
    const y = (year && Number(year) >= 2000 && Number(year) <= 2100) ? Number(year) : vnYear;
    dateClause = `AND YEAR(i.issued_at) = ${y}`;
  } else if (p === 'all') {
    dateClause = '';
  }

  const sql = `
    SELECT
      COALESCE(br.name, N'Toàn hệ thống') AS branch_name,
      COUNT(i.id) AS total_invoices,
      COALESCE(SUM(i.court_fee), 0) AS total_court_fee,
      COALESCE(SUM(i.supplement_amount), 0) AS total_supplement_amount,
      COALESCE(SUM(i.discount_amount), 0) AS total_discount,
      COALESCE(SUM(i.total_amount), 0) AS total_revenue
    FROM invoices i
    LEFT JOIN branches br ON i.branch_id = br.id
    WHERE 1=1
      ${branchClause}
      ${dateClause}
    GROUP BY br.name
    ORDER BY br.name ASC
  `;

  return await executeQuery(sql, {});
}

/**
 * [BRANCH_MANAGER, ADMIN] Thống kê sản phẩm quầy bán chạy & cảnh báo sắp hết hàng
 */
export async function getTopCounterProducts(userContext) {
  assertRole(userContext, ['BRANCH_MANAGER', 'ADMIN']);
  const effectiveBranchId = userContext.role === 'ADMIN' ? null : Number(userContext.branchId || 1);
  const branchClause = effectiveBranchId ? `AND i.branch_id = ${effectiveBranchId}` : '';

  const sql = `
    SELECT TOP 10
      ii.description AS product_name,
      SUM(ii.quantity) AS total_sold_qty,
      SUM(ii.amount) AS total_sales_amount
    FROM invoice_items ii
    INNER JOIN invoices i ON ii.invoice_id = i.id
    WHERE ii.item_type = 'Supplement'
      ${branchClause}
    GROUP BY ii.description
    ORDER BY SUM(ii.quantity) DESC
  `;

  return await executeQuery(sql, {});
}

/**
 * [ADMIN ONLY] Nhật ký kiểm toán hệ thống gần nhất
 */
export async function getAuditLogSummary(userContext) {
  assertRole(userContext, ['ADMIN']);

  const sql = `
    SELECT TOP 10
      action,
      entity_name,
      entity_id,
      performer_name,
      new_value,
      created_at
    FROM audit_logs
    ORDER BY created_at DESC
  `;

  return await executeQuery(sql, {});
}
