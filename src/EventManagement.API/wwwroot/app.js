// XYZ Events - Event Management System SPA
let token = localStorage.getItem('ems_token') || '';
let me = null;

async function api(path, method = 'GET', body = null) {
  const res = await fetch('/api' + path, {
    method,
    headers: {
      'Content-Type': 'application/json',
      ...(token ? { 'Authorization': 'Bearer ' + token } : {})
    },
    body: body ? JSON.stringify(body) : null
  });
  let data = null;
  const text = await res.text();
  try { data = text ? JSON.parse(text) : null; } catch { data = null; }
  if (!res.ok) {
    const validationMsg = data && data.errors
      ? Object.values(data.errors).flat().join(' ')
      : '';
    throw new Error((data && (data.error || validationMsg || data.title)) || ('Request failed (' + res.status + ')'));
  }
  return data;
}

function toast(msg, ok = true) {
  const t = document.getElementById('toast');
  t.textContent = msg;
  t.className = 'toast ' + (ok ? 'ok' : 'err');
  t.hidden = false;
  setTimeout(() => { t.hidden = true; }, 3200);
}

function fmt(dt) {
  return new Date(dt).toLocaleString('en-IN', { day: '2-digit', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' });
}
function esc(s) {
  return String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
}

// ---------------- Auth ----------------
function switchAuth(which) {
  document.getElementById('tabLogin').classList.toggle('active', which === 'login');
  document.getElementById('tabRegister').classList.toggle('active', which === 'register');
  document.getElementById('loginForm').hidden = which !== 'login';
  document.getElementById('registerForm').hidden = which !== 'register';
  document.getElementById('resetForm').hidden = true;
  document.getElementById('authMsg').textContent = '';
}
function showReset(e) {
  e.preventDefault();
  document.getElementById('loginForm').hidden = true;
  document.getElementById('registerForm').hidden = true;
  document.getElementById('resetForm').hidden = false;
}
function showLogin(e) { e.preventDefault(); switchAuth('login'); }
function fillLogin(email, pw) {
  switchAuth('login');
  document.getElementById('loginEmail').value = email;
  document.getElementById('loginPassword').value = pw;
}

document.getElementById('loginForm').addEventListener('submit', async (e) => {
  e.preventDefault();
  const msg = document.getElementById('authMsg');
  try {
    const data = await api('/auth/login', 'POST', {
      email: document.getElementById('loginEmail').value,
      password: document.getElementById('loginPassword').value
    });
    setSession(data);
  } catch (err) { msg.textContent = err.message; msg.className = 'msg err'; }
});

document.getElementById('registerForm').addEventListener('submit', async (e) => {
  e.preventDefault();
  const msg = document.getElementById('authMsg');
  try {
    const data = await api('/auth/register', 'POST', {
      fullName: document.getElementById('regName').value,
      email: document.getElementById('regEmail').value,
      password: document.getElementById('regPassword').value
    });
    setSession(data);
  } catch (err) { msg.textContent = err.message; msg.className = 'msg err'; }
});

async function requestReset() {
  const email = document.getElementById('resetEmail').value;
  try {
    const data = await api('/auth/forgot-password', 'POST', { email });
    if (data.resetToken) {
      document.getElementById('resetTokenBox').hidden = false;
      document.getElementById('resetToken').value = data.resetToken;
    }
    toast(data.message || 'Token generated');
  } catch (err) { toast(err.message, false); }
}

async function doReset() {
  try {
    const data = await api('/auth/reset-password', 'POST', {
      email: document.getElementById('resetEmail').value,
      token: document.getElementById('resetToken').value,
      newPassword: document.getElementById('resetNewPassword').value
    });
    toast(data.message);
    switchAuth('login');
  } catch (err) { toast(err.message, false); }
}

function setSession(data) {
  token = data.token;
  me = data.user;
  localStorage.setItem('ems_token', token);
  enterApp();
}

function logout() {
  token = ''; me = null;
  localStorage.removeItem('ems_token');
  document.getElementById('appView').hidden = true;
  document.getElementById('authView').hidden = false;
}

async function enterApp() {
  if (!me) {
    try { me = await api('/auth/me'); } catch { logout(); return; }
  }
  document.getElementById('authView').hidden = true;
  document.getElementById('appView').hidden = false;
  document.getElementById('userName').textContent = me.fullName;
  document.getElementById('userRole').textContent = me.role === 'Admin' ? 'Super Admin' : me.role;
  document.querySelectorAll('.staff-only').forEach(el => el.style.display = (me.role === 'Organiser' || me.role === 'Admin') ? '' : 'none');
  document.querySelectorAll('.admin-only').forEach(el => el.style.display = me.role === 'Admin' ? '' : 'none');
  document.querySelectorAll('.participant-only').forEach(el => el.style.display = me.role === 'Participant' ? '' : 'none');
  document.getElementById('profileName').value = me.fullName;
  document.getElementById('profileEmail').value = me.email;
  document.getElementById('profilePhone').value = me.phoneNumber || '';
  document.getElementById('profileRole').value = me.role === 'Admin' ? 'Super Admin' : me.role;
  showView('dashboard');
  refreshUnread();
}

async function refreshUnread() {
  try {
    const d = await api('/notifications/unread-count');
    const b = document.getElementById('unreadBadge');
    b.textContent = d.unread;
    b.hidden = d.unread === 0;
  } catch { /* ignore */ }
}

// ---------------- Views ----------------
function showView(name) {
  document.querySelectorAll('.view').forEach(v => v.hidden = true);
  document.getElementById('view-' + name).hidden = false;
  document.querySelectorAll('.nav-btn').forEach(b => b.classList.toggle('active', b.dataset.view === name));
  if (name === 'dashboard') loadDashboard();
  if (name === 'browse') loadBrowse();
  if (name === 'mybookings') loadBookings();
  if (name === 'myevents') loadMyEvents();
  if (name === 'notifications') loadNotifications();
  if (name === 'admin') loadUsers();
}

const DASH_LABELS = {
  totalUsers: 'Total Users', totalOrganisers: 'Organisers', totalParticipants: 'Participants',
  totalEvents: 'Total Events', publishedEvents: 'Published Events', totalBookings: 'Active Bookings',
  confirmedBookings: 'Confirmed Bookings', waitlistedBookings: 'Waitlisted',
  myEvents: 'My Events', draftEvents: 'Draft Events', myBookings: 'My Bookings',
  confirmed: 'Confirmed', waitlisted: 'Waitlisted', upcomingEvents: 'Upcoming Events'
};

async function loadDashboard() {
  const d = await api('/dashboard');
  const cards = document.getElementById('dashCards');
  cards.innerHTML = Object.keys(d)
    .filter(k => k !== 'role')
    .map(k => `<div class="stat"><div class="stat-num">${d[k]}</div><div class="stat-label">${DASH_LABELS[k] || k}</div></div>`)
    .join('');
}

async function loadBrowse() {
  const search = document.getElementById('searchBox').value;
  const cat = document.getElementById('categoryFilter').value;
  const events = await api('/events?search=' + encodeURIComponent(search) + '&category=' + encodeURIComponent(cat));
  const grid = document.getElementById('eventGrid');
  if (!events.length) { grid.innerHTML = '<p class="empty">No published events found.</p>'; return; }
  grid.innerHTML = events.map(e => `
    <div class="event-card">
      <div class="event-top"><span class="chip">${esc(e.category)}</span>
      <span class="seats ${e.seatsLeft === 0 ? 'full' : ''}">${e.seatsLeft > 0 ? e.seatsLeft + ' seats left' : 'FULL - waitlist open'}</span></div>
      <h3>${esc(e.title)}</h3>
      <p class="desc">${esc(e.description)}</p>
      <p class="meta">📍 ${esc(e.venue)}</p>
      <p class="meta">🗓 ${fmt(e.startDateTime)} - ${fmt(e.endDateTime)}</p>
      <p class="meta">👤 ${esc(e.organiserName)} · Capacity ${e.capacity} · Confirmed ${e.confirmedCount}${e.waitlistCount ? ' · Waitlist ' + e.waitlistCount : ''}</p>
      ${me.role === 'Participant'
        ? `<button class="btn primary full" onclick="bookEvent('${e.id}')">Book Now</button>`
        : '<p class="hint">Login as a Participant to book.</p>'}
    </div>`).join('');
}

async function bookEvent(id) {
  try {
    const b = await api('/bookings', 'POST', { eventId: id });
    toast(b.status === 'Confirmed' ? 'Seat confirmed! Check Notifications.' : 'Event full - you are waitlisted at position ' + b.waitlistPosition);
    loadBrowse(); refreshUnread();
  } catch (err) { toast(err.message, false); }
}

async function loadBookings() {
  const bookings = await api('/bookings/mine');
  const list = document.getElementById('bookingList');
  if (!bookings.length) { list.innerHTML = '<p class="empty">No bookings yet. Browse events to book your first seat.</p>'; return; }
  list.innerHTML = bookings.map(b => `
    <div class="row-card">
      <div>
        <b>${esc(b.eventTitle)}</b>
        <div class="meta">🗓 ${fmt(b.eventStart)} · 📍 ${esc(b.eventVenue)}</div>
        <div class="meta">Booked on ${fmt(b.bookedAt)}</div>
      </div>
      <div class="row-actions">
        <span class="status ${b.status.toLowerCase()}">${b.status}${b.status === 'Waitlisted' ? ' #' + b.waitlistPosition : ''}</span>
        ${b.status !== 'Cancelled' ? `<button class="btn danger small" onclick="cancelBooking('${b.id}')">Cancel</button>` : ''}
      </div>
    </div>`).join('');
}

async function cancelBooking(id) {
  if (!confirm('Cancel this booking?')) return;
  try { await api('/bookings/' + id, 'DELETE'); toast('Booking cancelled'); loadBookings(); refreshUnread(); }
  catch (err) { toast(err.message, false); }
}

// ---------------- Organiser ----------------
async function loadMyEvents() {
  const events = await api('/events/mine');
  const list = document.getElementById('myEventList');
  if (!events.length) { list.innerHTML = '<p class="empty">No events yet. Create your first event.</p>'; return; }
  list.innerHTML = events.map(e => `
    <div class="row-card">
      <div>
        <b>${esc(e.title)}</b> <span class="status ${e.status.toLowerCase()}">${e.status}</span>
        <div class="meta">${esc(e.category)} · 🗓 ${fmt(e.startDateTime)} · 📍 ${esc(e.venue)}</div>
        <div class="meta">Capacity ${e.capacity} · Confirmed ${e.confirmedCount} · Waitlist ${e.waitlistCount}</div>
      </div>
      <div class="row-actions wrap">
        ${e.status === 'Draft' ? `<button class="btn small primary" onclick="publishEvent('${e.id}')">Publish</button>` : ''}
        ${(e.status === 'Draft' || e.status === 'Published') ? `<button class="btn small" onclick="openEventModal('${e.id}')">Edit</button>` : ''}
        ${e.status === 'Published' ? `<button class="btn small" onclick="remindEvent('${e.id}')">Send Reminder</button>` : ''}
        ${(e.status === 'Draft' || e.status === 'Published') ? `<button class="btn small" onclick="showAttendance('${e.id}')">Attendance</button>` : ''}
        ${(e.status === 'Draft' || e.status === 'Published') ? `<button class="btn small danger" onclick="cancelEvent('${e.id}')">Cancel Event</button>` : ''}
        <button class="btn small danger" onclick="deleteEvent('${e.id}')">Delete</button>
      </div>
    </div>`).join('');
}

function toLocalInput(dt) {
  const d = new Date(dt);
  const pad = n => String(n).padStart(2, '0');
  return d.getFullYear() + '-' + pad(d.getMonth() + 1) + '-' + pad(d.getDate()) + 'T' + pad(d.getHours()) + ':' + pad(d.getMinutes());
}

async function openEventModal(id) {
  document.getElementById('eventMsg').textContent = '';
  if (id) {
    const e = await api('/events/' + id);
    document.getElementById('eventModalTitle').textContent = 'Edit Event';
    document.getElementById('evId').value = e.id;
    document.getElementById('evTitle').value = e.title;
    document.getElementById('evDesc').value = e.description;
    document.getElementById('evCategory').value = e.category;
    document.getElementById('evStart').value = toLocalInput(e.startDateTime);
    document.getElementById('evEnd').value = toLocalInput(e.endDateTime);
    document.getElementById('evVenue').value = e.venue;
    document.getElementById('evCapacity').value = e.capacity;
  } else {
    document.getElementById('eventModalTitle').textContent = 'Create Event';
    document.getElementById('evId').value = '';
    ['evTitle', 'evDesc', 'evVenue'].forEach(i => document.getElementById(i).value = '');
    document.getElementById('evCategory').selectedIndex = 0;
    document.getElementById('evCapacity').value = 50;
    const now = new Date(Date.now() + 7 * 864e5);
    document.getElementById('evStart').value = toLocalInput(now);
    document.getElementById('evEnd').value = toLocalInput(new Date(now.getTime() + 2 * 36e5));
  }
  document.getElementById('eventModal').hidden = false;
}
function closeEventModal() { document.getElementById('eventModal').hidden = true; }

async function saveEvent() {
  const id = document.getElementById('evId').value;
  const msg = document.getElementById('eventMsg');
  msg.textContent = '';

  const title = document.getElementById('evTitle').value.trim();
  const description = document.getElementById('evDesc').value.trim();
  const category = document.getElementById('evCategory').value;
  const startRaw = document.getElementById('evStart').value;
  const endRaw = document.getElementById('evEnd').value;
  const venue = document.getElementById('evVenue').value.trim();
  const capacity = parseInt(document.getElementById('evCapacity').value, 10);

  if (title.length < 3) { msg.textContent = 'Title must be at least 3 characters.'; msg.className = 'msg err'; return; }
  if (!description) { msg.textContent = 'Description is required.'; msg.className = 'msg err'; return; }
  if (!startRaw || !endRaw) { msg.textContent = 'Start and end date/time are required.'; msg.className = 'msg err'; return; }
  if (!venue) { msg.textContent = 'Venue is required.'; msg.className = 'msg err'; return; }
  if (!Number.isInteger(capacity) || capacity < 1 || capacity > 100000) {
    msg.textContent = 'Capacity must be between 1 and 100000.'; msg.className = 'msg err'; return;
  }

  const startDate = new Date(startRaw);
  const endDate = new Date(endRaw);
  if (Number.isNaN(startDate.getTime()) || Number.isNaN(endDate.getTime())) {
    msg.textContent = 'Please enter valid start and end dates.'; msg.className = 'msg err'; return;
  }
  if (endDate <= startDate) {
    msg.textContent = 'End time must be after start time.'; msg.className = 'msg err'; return;
  }

  const body = {
    title,
    description,
    category,
    startDateTime: startDate.toISOString(),
    endDateTime: endDate.toISOString(),
    venue,
    capacity
  };
  try {
    if (id) await api('/events/' + id, 'PUT', body);
    else await api('/events', 'POST', body);
    closeEventModal(); toast('Event saved'); loadMyEvents();
  } catch (err) {
    msg.textContent = err.message; msg.className = 'msg err';
  }
}

async function publishEvent(id) {
  try { await api('/events/' + id + '/publish', 'POST'); toast('Event published'); loadMyEvents(); }
  catch (err) { toast(err.message, false); }
}
async function cancelEvent(id) {
  if (!confirm('Cancel this event? All bookings will be cancelled and participants notified.')) return;
  try { await api('/events/' + id + '/cancel', 'POST'); toast('Event cancelled'); loadMyEvents(); refreshUnread(); }
  catch (err) { toast(err.message, false); }
}
async function deleteEvent(id) {
  if (!confirm('Delete this event permanently?')) return;
  try { await api('/events/' + id, 'DELETE'); toast('Event deleted'); loadMyEvents(); }
  catch (err) { toast(err.message, false); }
}
async function remindEvent(id) {
  try { const d = await api('/events/' + id + '/remind', 'POST'); toast(d.message); }
  catch (err) { toast(err.message, false); }
}

async function showAttendance(id) {
  try {
    const r = await api('/reports/events/' + id + '/attendance');
    document.getElementById('attTitle').textContent = 'Attendance - ' + r.eventTitle;
    document.getElementById('attCsvBtn').onclick = () => downloadCsv(id);
    const rows = r.attendees.length
      ? r.attendees.map(a => `<tr><td>${esc(a.participantName)}</td><td>${esc(a.email)}</td><td>${a.status}</td><td>${fmt(a.bookedAt)}</td></tr>`).join('')
      : '<tr><td colspan="4">No bookings yet.</td></tr>';
    document.getElementById('attBody').innerHTML =
      `<p class="meta">Capacity ${r.capacity} · Confirmed ${r.confirmed} · Waitlisted ${r.waitlisted}</p>
       <table class="tbl"><tr><th>Name</th><th>Email</th><th>Status</th><th>Booked At</th></tr>${rows}</table>`;
    document.getElementById('attModal').hidden = false;
  } catch (err) { toast(err.message, false); }
}

async function downloadCsv(id) {
  const res = await fetch('/api/reports/events/' + id + '/attendance.csv', {
    headers: { 'Authorization': 'Bearer ' + token }
  });
  if (!res.ok) { toast('Could not download CSV', false); return; }
  const blob = await res.blob();
  const a = document.createElement('a');
  a.href = URL.createObjectURL(blob);
  a.download = 'attendance.csv';
  a.click();
  URL.revokeObjectURL(a.href);
}

// ---------------- Notifications ----------------
async function loadNotifications() {
  const items = await api('/notifications');
  const list = document.getElementById('notifList');
  if (!items.length) { list.innerHTML = '<p class="empty">No notifications yet.</p>'; return; }
  list.innerHTML = items.map(n => `
    <div class="row-card ${n.isRead ? '' : 'unread'}">
      <div><b>${esc(n.title)}</b><div class="meta">${esc(n.message)}</div>
      <div class="meta">${fmt(n.createdAt)} · ${esc(n.type)}</div></div>
      ${n.isRead ? '' : `<button class="btn small" onclick="markRead('${n.id}')">Mark read</button>`}
    </div>`).join('');
}
async function markRead(id) { await api('/notifications/' + id + '/read', 'POST'); loadNotifications(); refreshUnread(); }
async function markAllRead() { await api('/notifications/read-all', 'POST'); loadNotifications(); refreshUnread(); }

// ---------------- Admin ----------------
async function loadUsers() {
  const users = await api('/admin/users');
  const list = document.getElementById('userList');
  list.innerHTML = users.map(u => `
    <div class="row-card">
      <div><b>${esc(u.fullName)}</b> <span class="chip">${u.role === 'Admin' ? 'Super Admin' : u.role}</span>
      <div class="meta">${esc(u.email)} · Joined ${fmt(u.createdAt)} · ${u.isActive ? 'Active' : 'DEACTIVATED'}</div></div>
      <div class="row-actions wrap">
        <select onchange="changeRole('${u.id}', this.value)">
          ${['Admin', 'Organiser', 'Participant'].map(r => `<option ${r === u.role ? 'selected' : ''}>${r}</option>`).join('')}
        </select>
        <button class="btn small" onclick="toggleActive('${u.id}', ${!u.isActive})">${u.isActive ? 'Deactivate' : 'Activate'}</button>
      </div>
    </div>`).join('');
}
async function createStaff() {
  const msg = document.getElementById('adminMsg');
  try {
    await api('/admin/users', 'POST', {
      fullName: document.getElementById('staffName').value,
      email: document.getElementById('staffEmail').value,
      password: document.getElementById('staffPassword').value,
      role: document.getElementById('staffRole').value
    });
    msg.textContent = 'Account created.'; msg.className = 'msg ok';
    loadUsers();
  } catch (err) { msg.textContent = err.message; msg.className = 'msg err'; }
}
async function changeRole(id, role) {
  try { await api('/admin/users/' + id + '/role', 'PUT', { role }); toast('Role updated'); loadUsers(); }
  catch (err) { toast(err.message, false); }
}
async function toggleActive(id, active) {
  try { await api('/admin/users/' + id + '/active', 'PUT', { isActive: active }); loadUsers(); }
  catch (err) { toast(err.message, false); }
}

// ---------------- Profile ----------------
async function saveProfile() {
  const msg = document.getElementById('profileMsg');
  try {
    me = await api('/auth/profile', 'PUT', {
      fullName: document.getElementById('profileName').value,
      phoneNumber: document.getElementById('profilePhone').value || null
    });
    document.getElementById('userName').textContent = me.fullName;
    msg.textContent = 'Profile updated.'; msg.className = 'msg ok';
  } catch (err) { msg.textContent = err.message; msg.className = 'msg err'; }
}

// ---------------- Boot ----------------
if (token) enterApp();
