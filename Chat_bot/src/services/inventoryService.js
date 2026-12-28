import { executeQuery } from '../config/db.js';

export async function getBranchInfos({ branchName = '', branchId = null } = {}) {
  const br = `%${branchName.trim()}%`;
  const branchIdClause = branchId ? `AND id = ${Number(branchId)}` : '';
  const sql = `
    SELECT TOP 15
      id,
      name,
      address,
      district,
      city,
      phone,
      CONVERT(varchar(5), open_time, 108) AS open_time,
      CONVERT(varchar(5), close_time, 108) AS close_time,
      status
    FROM branches
    WHERE deleted_at IS NULL
      ${branchIdClause}
      AND (name LIKE @br OR district LIKE @br OR address LIKE @br OR @br = '%%')
    ORDER BY id ASC
  `;
  return await executeQuery(sql, { br });
}

/**
 * Tìm kiếm sân thể thao theo từ khóa, chi nhánh hoặc loại sân
 */
export async function searchCourts({ keyword = '', branchName = '', courtType = '', branchId = null } = {}) {
  const kw = `%${keyword.trim()}%`;
  const br = `%${branchName.trim()}%`;
  const ct = `%${courtType.trim()}%`;
  const branchIdClause = branchId ? `AND b.id = ${Number(branchId)}` : '';

  const sql = `
    SELECT TOP 60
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
    ORDER BY b.id, ct.id, c.id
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

export function getVietnamNow() {
  return new Date(Date.now() + 7 * 60 * 60 * 1000);
}

export function getVietnamIsoDate(offsetDays = 0) {
  const vn = new Date(Date.now() + 7 * 60 * 60 * 1000 + offsetDays * 24 * 60 * 60 * 1000);
  const y = vn.getUTCFullYear();
  const m = String(vn.getUTCMonth() + 1).padStart(2, '0');
  const d = String(vn.getUTCDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

export function getVietnamTimeHHMM() {
  const vn = getVietnamNow();
  const hh = String(vn.getUTCHours()).padStart(2, '0');
  const mm = String(vn.getUTCMinutes()).padStart(2, '0');
  return `${hh}:${mm}`;
}

export function isValidIsoDate(dateStr) {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(dateStr)) return false;
  const [y, m, d] = dateStr.split('-').map(Number);
  const dt = new Date(Date.UTC(y, m - 1, d));
  return dt.getUTCFullYear() === y && dt.getUTCMonth() === m - 1 && dt.getUTCDate() === d;
}

/**
 * Truy vấn đầy đủ trạng thái từng ca sân khớp 100% logic CourtService.cs & CourtMatrixGrid.cs:
 * - Occupied: bs.status = 'Active' AND bk.status NOT IN ('Cancelled','Expired','NoShow')
 *             AND NOT (bk.status = 'Holding' AND bk.hold_expires_at <= GETUTCDATE())
 * - Maintenance: branch.status = 'Locked' OR court.status = 'Maintenance' OR active slot_block
 * - Past: targetDate < todayVn OR (targetDate == todayVn AND end_time <= currentTimeVn)
 * - Available: các ca còn lại thực sự đặt được
 */
export async function getCourtScheduleOverview({
  date = '',
  branchName = '',
  courtType = '',
  courtName = '',
  branchId = null,
  startHour = null,
  endHour = null,
  includeCustomerInfo = false,
} = {}) {
  const todayVn = getVietnamIsoDate(0);
  const currentTimeVn = getVietnamTimeHHMM();
  const trimmedDate = String(date || '').trim();
  const targetDate = isValidIsoDate(trimmedDate) ? trimmedDate : todayVn;
  const isPastDate = targetDate < todayVn;
  const isToday = targetDate === todayVn;

  const br = `%${String(branchName || '').trim()}%`;
  const ct = `%${String(courtType || '').trim()}%`;
  const cn = `%${String(courtName || '').trim()}%`;
  const branchIdClause = branchId ? `AND b.id = ${Number(branchId)}` : '';
  const timeClause = (startHour !== null && startHour !== undefined && endHour !== null && endHour !== undefined)
    ? `AND DATEPART(HOUR, ts.start_time) >= ${Number(startHour)} AND DATEPART(HOUR, ts.start_time) < ${Number(endHour)}`
    : '';

  const bookingSelect = includeCustomerInfo
    ? `occ.booking_code, occ.customer_name,`
    : `NULL AS booking_code, NULL AS customer_name,`;

  const sql = `
    SELECT
      b.name AS branch_name,
      b.status AS branch_status,
      c.name AS court_name,
      c.status AS court_status,
      ct.name AS court_type,
      ts.slot_index,
      CONVERT(varchar(5), ts.start_time, 108) AS start_time,
      CONVERT(varchar(5), ts.end_time, 108) AS end_time,
      ts.slot_type,
      occ.booking_status,
      ${bookingSelect}
      CASE
        WHEN b.status <> 'Active' OR c.status <> 'Active' OR blk.id IS NOT NULL THEN 'Maintenance'
        WHEN occ.booking_status = 'CheckedIn' THEN 'InUse'
        WHEN occ.booking_status = 'Holding' THEN 'Holding'
        WHEN occ.booking_status IS NOT NULL THEN 'Booked'
        WHEN '${targetDate}' < '${todayVn}' THEN 'Past'
        WHEN '${targetDate}' = '${todayVn}' AND CONVERT(varchar(5), ts.end_time, 108) <= '${currentTimeVn}' THEN 'Past'
        ELSE 'Available'
      END AS slot_state
    FROM courts c
    INNER JOIN branches b ON c.branch_id = b.id
    INNER JOIN court_types ct ON c.court_type_id = ct.id
    INNER JOIN time_slots ts ON ts.branch_id = b.id AND ts.is_active = 1
    OUTER APPLY (
      SELECT TOP 1
        bk.status AS booking_status,
        bk.code AS booking_code,
        u.full_name AS customer_name
      FROM booking_slots bs
      INNER JOIN bookings bk ON bs.booking_id = bk.id
      LEFT JOIN users u ON bk.customer_id = u.id
      WHERE bs.court_id = c.id
        AND bs.slot_id = ts.id
        AND bs.slot_date = @targetDate
        AND bs.status = 'Active'
        AND bk.status NOT IN ('Cancelled', 'Expired', 'NoShow')
        AND NOT (bk.status = 'Holding' AND bk.hold_expires_at <= GETUTCDATE())
      ORDER BY bs.id DESC
    ) occ
    OUTER APPLY (
      SELECT TOP 1 sb.id
      FROM slot_blocks sb
      LEFT JOIN time_slots ts_s ON sb.start_slot_id = ts_s.id
      LEFT JOIN time_slots ts_e ON sb.end_slot_id = ts_e.id
      WHERE sb.court_id = c.id
        AND sb.cancelled_at IS NULL
        AND @targetDate BETWEEN sb.start_date AND sb.end_date
        AND (sb.start_slot_id IS NULL OR ts.slot_index >= ts_s.slot_index)
        AND (sb.end_slot_id IS NULL OR ts.slot_index <= ts_e.slot_index)
    ) blk
    WHERE c.deleted_at IS NULL
      AND b.deleted_at IS NULL
      AND ct.deleted_at IS NULL
      ${branchIdClause}
      ${timeClause}
      AND (b.name LIKE @br OR b.district LIKE @br OR @br = '%%')
      AND (ct.name LIKE @ct OR @ct = '%%')
      AND (c.name LIKE @cn OR @cn = '%%')
    ORDER BY b.id, c.id, ts.slot_index
  `;

  const rows = await executeQuery(sql, { targetDate, br, ct, cn });

  const available = [];
  const occupied = [];
  const past = [];
  const maintenance = [];

  for (const r of rows || []) {
    switch (r.slot_state) {
      case 'Available':
        available.push(r);
        break;
      case 'Booked':
      case 'Holding':
      case 'InUse':
        occupied.push(r);
        break;
      case 'Past':
        past.push(r);
        break;
      case 'Maintenance':
        maintenance.push(r);
        break;
    }
  }

  return {
    date: targetDate,
    todayVn,
    currentTimeVn,
    isPastDate,
    isToday,
    rows: rows || [],
    available,
    occupied,
    past,
    maintenance,
  };
}

/**
 * Kiểm tra khung giờ còn trống thực sự đặt được (loại bỏ ca đã đặt, giữ chỗ còn hạn, bảo trì và ca quá giờ)
 */
export async function checkAvailableSlots({
  date = '',
  branchName = '',
  courtType = '',
  courtName = '',
  branchId = null,
  startHour = null,
  endHour = null,
} = {}) {
  const overview = await getCourtScheduleOverview({
    date,
    branchName,
    courtType,
    courtName,
    branchId,
    startHour,
    endHour,
    includeCustomerInfo: false,
  });

  if (overview.isPastDate) return [];
  return overview.available.slice(0, 100);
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
