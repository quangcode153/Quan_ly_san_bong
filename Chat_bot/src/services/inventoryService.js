import { executeQuery } from '../config/db.js';

/**
 * Tìm kiếm sân thể thao theo từ khóa, chi nhánh hoặc loại sân
 */
export async function searchCourts({ keyword = '', branchName = '', courtType = '', branchId = null } = {}) {
  const kw = `%${keyword.trim()}%`;
  const br = `%${branchName.trim()}%`;
  const ct = `%${courtType.trim()}%`;
  const branchIdClause = branchId ? `AND b.id = ${Number(branchId)}` : '';

  const sql = `
    SELECT TOP 15
      c.id,
      c.name AS court_name,
      ct.name AS court_type,
      b.name AS branch_name,
      b.address,
      b.district,
      b.city,
      b.open_time,
      b.close_time,
      c.capacity,
      c.status,
      c.live_status
    FROM courts c
    INNER JOIN branches b ON c.branch_id = b.id
    INNER JOIN court_types ct ON c.court_type_id = ct.id
    WHERE c.deleted_at IS NULL
      AND b.deleted_at IS NULL
      AND ct.deleted_at IS NULL
      ${branchIdClause}
      AND (c.name LIKE @kw OR ct.name LIKE @kw OR b.name LIKE @kw OR b.district LIKE @kw OR @kw = '%%')
      AND (b.name LIKE @br OR b.district LIKE @br OR @br = '%%')
      AND (ct.name LIKE @ct OR @ct = '%%')
    ORDER BY b.name, ct.name, c.name
  `;

  return await executeQuery(sql, { kw, br, ct });
}

/**
 * Tra cứu bảng giá thuê sân theo tên sân, chi nhánh hoặc loại sân
 */
export async function getCourtPrices({ courtName = '', branchName = '', courtType = '', branchId = null } = {}) {
  const cn = `%${courtName.trim()}%`;
  const br = `%${branchName.trim()}%`;
  const ct = `%${courtType.trim()}%`;
  const branchIdClause = branchId ? `AND b.id = ${Number(branchId)}` : '';

  const sql = `
    SELECT TOP 20
      b.name AS branch_name,
      COALESCE(c.name, N'Tất cả sân cùng loại') AS court_name,
      COALESCE(ct.name, N'Tất cả loại sân') AS court_type,
      pr.day_type,
      pr.slot_type,
      pr.price,
      pr.valid_from,
      pr.valid_to
    FROM price_rules pr
    INNER JOIN branches b ON pr.branch_id = b.id
    LEFT JOIN courts c ON pr.court_id = c.id
    LEFT JOIN court_types ct ON pr.court_type_id = ct.id
    WHERE b.deleted_at IS NULL
      ${branchIdClause}
      AND (pr.valid_to IS NULL OR pr.valid_to >= CAST(GETDATE() AS date))
      AND (c.name LIKE @cn OR @cn = '%%')
      AND (b.name LIKE @br OR @br = '%%')
      AND (ct.name LIKE @ct OR @ct = '%%')
    ORDER BY b.name, pr.day_type, pr.slot_type, pr.price
  `;

  return await executeQuery(sql, { cn, br, ct });
}

/**
 * Kiểm tra khung giờ còn trống theo ngày (YYYY-MM-DD), chi nhánh, loại sân
 */
export async function checkAvailableSlots({ date = '', branchName = '', courtType = '', branchId = null } = {}) {
  const targetDate = date && /^\d{4}-\d{2}-\d{2}$/.test(date.trim())
    ? date.trim()
    : new Date().toISOString().slice(0, 10);
  const br = `%${branchName.trim()}%`;
  const ct = `%${courtType.trim()}%`;
  const branchIdClause = branchId ? `AND b.id = ${Number(branchId)}` : '';

  const sql = `
    SELECT TOP 25
      b.name AS branch_name,
      c.name AS court_name,
      ct.name AS court_type,
      ts.slot_index,
      CONVERT(varchar(5), ts.start_time, 108) AS start_time,
      CONVERT(varchar(5), ts.end_time, 108) AS end_time,
      ts.slot_type
    FROM courts c
    INNER JOIN branches b ON c.branch_id = b.id
    INNER JOIN court_types ct ON c.court_type_id = ct.id
    INNER JOIN time_slots ts ON ts.branch_id = b.id AND ts.is_active = 1
    WHERE c.deleted_at IS NULL
      AND b.deleted_at IS NULL
      AND c.status = 'active'
      ${branchIdClause}
      AND (b.name LIKE @br OR b.district LIKE @br OR @br = '%%')
      AND (ct.name LIKE @ct OR @ct = '%%')
      AND NOT EXISTS (
        SELECT 1
        FROM booking_slots bs
        WHERE bs.court_id = c.id
          AND bs.slot_id = ts.id
          AND bs.slot_date = @targetDate
          AND bs.status NOT IN ('cancelled', 'rejected')
      )
    ORDER BY b.name, c.name, ts.slot_index
  `;

  return await executeQuery(sql, { targetDate, br, ct });
}

/**
 * Lấy danh sách dịch vụ đi kèm và dụng cụ cho thuê
 */
export async function getServicesAndEquipment({ branchName = '', branchId = null } = {}) {
  const br = `%${branchName.trim()}%`;
  const branchIdClause = branchId ? `AND b.id = ${Number(branchId)}` : '';

  const servicesSql = `
    SELECT TOP 30 * FROM (
      SELECT
        b.name AS branch_name,
        s.name,
        s.unit,
        s.price,
        s.stock_qty
      FROM services s
      INNER JOIN branches b ON s.branch_id = b.id
      WHERE s.deleted_at IS NULL
        AND s.is_active = 1
        ${branchIdClause}
        AND (b.name LIKE @br OR @br = '%%')
      UNION ALL
      SELECT
        b.name AS branch_name,
        cp.name,
        cp.unit,
        cp.price,
        cp.stock_qty
      FROM counter_products cp
      INNER JOIN branches b ON cp.branch_id = b.id
      WHERE cp.deleted_at IS NULL
        AND cp.is_active = 1
        AND cp.stock_qty > 0
        ${branchIdClause}
        AND (b.name LIKE @br OR @br = '%%')
    ) AS combined
    ORDER BY branch_name, name
  `;

  return await executeQuery(servicesSql, { br });
}

/**
 * Lấy danh sách mã giảm giá (vouchers) đang hoạt động
 */
export async function getActivePromotions({ branchId = null } = {}) {
  const branchIdClause = branchId ? `AND (v.branch_id IS NULL OR v.branch_id = ${Number(branchId)})` : '';
  const sql = `
    SELECT TOP 10
      v.code,
      v.discount_type,
      v.value,
      v.max_discount,
      v.min_order,
      v.valid_from,
      v.valid_to,
      b.name AS branch_name
    FROM vouchers v
    LEFT JOIN branches b ON v.branch_id = b.id
    WHERE v.is_active = 1
      ${branchIdClause}
      AND (v.valid_from IS NULL OR v.valid_from <= GETDATE())
      AND (v.valid_to IS NULL OR v.valid_to >= GETDATE())
      AND (v.usage_limit IS NULL OR v.used_count < v.usage_limit)
    ORDER BY v.id DESC
  `;

  return await executeQuery(sql);
}
