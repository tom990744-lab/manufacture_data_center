/* =====================================================================
   DataHub 制造数据中台 · 原型外壳与交互脚本
   - 渲染左侧菜单 / 顶栏 / 页签，保持各页面文件只写业务内容
   - 提供抽屉、弹窗、确认框、Toast、表格过滤、页签切换等原型交互
   - 纯前端静态演示，不连接后端接口
   ===================================================================== */
(function () {
  'use strict';

  var ROOT = document.body.dataset.root || './';
  var PAGE = document.body.dataset.page || '';
  var IS_LOGIN = PAGE === 'login';

  /* ------------------------------ 菜单定义 ------------------------------ */
  var NAV = [
    {
      name: '系统管理', items: [
        { key: 'users', label: '用户管理', icon: 'users', perm: 'user:view' },
        { key: 'roles', label: '角色管理', icon: 'shield', perm: 'role:view' },
        { key: 'permissions', label: '权限管理', icon: 'key', perm: 'permission:view' },
        { key: 'orgs', label: '组织管理', icon: 'org', perm: 'org:view' },
        { key: 'audit', label: '审计日志', icon: 'history', perm: 'auditlog:view' },
        { key: 'settings', label: '系统设置', icon: 'settings', perm: '' }
      ]
    },
    {
      name: '数据接入', items: [
        { key: 'connectors', label: '数据源管理', icon: 'plug', perm: 'connector:view' },
        { key: 'mappings', label: '字段映射', icon: 'swap', perm: 'mapping:view' }
      ]
    },
    {
      name: '主数据', items: [
        { key: 'mdm-codes', label: '编码映射', icon: 'link', perm: 'mdm:view', badge: 2 },
        { key: 'mdm-master', label: '主数据查询', icon: 'database', perm: 'mdm:view' }
      ]
    },
    {
      name: '调度中心', items: [
        { key: 'sync-jobs', label: '同步任务', icon: 'clock', perm: 'syncjob:view' },
        { key: 'batches', label: '批次日志', icon: 'list', perm: 'synclog:view' },
        { key: 'errors', label: '同步异常', icon: 'alert', perm: 'synclog:view', badge: 1 }
      ]
    },
    {
      name: '数据中心', items: [
        { key: 'orders', label: '标准单据', icon: 'doc', perm: 'standarddata:view' },
        { key: 'reconcile', label: '业财对账', icon: 'scale', perm: 'reconcile:view' }
      ]
    },
    {
      name: '数据服务', items: [
        { key: 'apps', label: '应用授权', icon: 'app', perm: 'app:view' }
      ]
    }
  ];

  var TITLES = {
    users: '用户管理', roles: '角色管理', permissions: '权限管理', orgs: '组织管理',
    audit: '审计日志', settings: '系统设置', connectors: '数据源管理', mappings: '字段映射',
    'mdm-codes': '主数据编码映射', 'mdm-master': '主数据查询', 'sync-jobs': '同步任务',
    batches: '批次日志', errors: '同步异常', orders: '标准单据', reconcile: '业财对账',
    apps: '应用授权', profile: '个人中心', login: '登录'
  };

  var ICONS = {
    users: '<path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2"/><circle cx="9" cy="7" r="4"/><path d="M22 21v-2a4 4 0 0 0-3-3.87"/>',
    shield: '<path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z"/><path d="M9 12l2 2 4-4"/>',
    key: '<circle cx="7.5" cy="15.5" r="4.5"/><path d="M10.7 12.3 21 2m-4 4 3 3m-6-3 2 2"/>',
    org: '<path d="M3 21h18M6 21V7l6-4 6 4v14"/><path d="M10 21v-5h4v5"/>',
    history: '<path d="M3 3v5h5"/><path d="M3.05 13A9 9 0 1 0 6 5.3L3 8"/><path d="M12 7v5l4 2"/>',
    settings: '<circle cx="12" cy="12" r="3"/><path d="M19.4 15a1.7 1.7 0 0 0 .34 1.87l.06.06a2 2 0 1 1-2.83 2.83l-.06-.06a1.7 1.7 0 0 0-1.87-.34 1.7 1.7 0 0 0-1.03 1.56V21a2 2 0 1 1-4 0v-.08a1.7 1.7 0 0 0-1.11-1.56 1.7 1.7 0 0 0-1.87.34l-.06.06a2 2 0 1 1-2.83-2.83l.06-.06A1.7 1.7 0 0 0 4.6 15a1.7 1.7 0 0 0-1.56-1.03H3a2 2 0 1 1 0-4h.08A1.7 1.7 0 0 0 4.6 9a1.7 1.7 0 0 0-.34-1.87l-.06-.06a2 2 0 1 1 2.83-2.83l.06.06A1.7 1.7 0 0 0 9 4.6a1.7 1.7 0 0 0 1.03-1.56V3a2 2 0 1 1 4 0v.08A1.7 1.7 0 0 0 15 4.6a1.7 1.7 0 0 0 1.87-.34l.06-.06a2 2 0 1 1 2.83 2.83l-.06.06A1.7 1.7 0 0 0 19.4 9v.08A1.7 1.7 0 0 0 20.92 10H21a2 2 0 1 1 0 4h-.08A1.7 1.7 0 0 0 19.4 15z"/>',
    plug: '<path d="M9 2v6M15 2v6"/><path d="M6 8h12v3a6 6 0 0 1-12 0V8z"/><path d="M12 17v5"/>',
    swap: '<path d="M7 16V4m0 0L3 8m4-4 4 4"/><path d="M17 8v12m0 0 4-4m-4 4-4-4"/>',
    link: '<path d="M9 17H7A5 5 0 0 1 7 7h2"/><path d="M15 7h2a5 5 0 0 1 0 10h-2"/><path d="M8 12h8"/>',
    database: '<ellipse cx="12" cy="5" rx="9" ry="3"/><path d="M3 5v6c0 1.66 4 3 9 3s9-1.34 9-3V5"/><path d="M3 11v6c0 1.66 4 3 9 3s9-1.34 9-3v-6"/>',
    clock: '<circle cx="12" cy="12" r="9"/><path d="M12 7v5l3.5 2"/>',
    list: '<path d="M8 6h13M8 12h13M8 18h13M3 6h.01M3 12h.01M3 18h.01"/>',
    alert: '<path d="M10.3 3.9 1.8 18a2 2 0 0 0 1.7 3h17a2 2 0 0 0 1.7-3L13.7 3.9a2 2 0 0 0-3.4 0z"/><path d="M12 9v4M12 17h.01"/>',
    doc: '<path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z"/><path d="M14 2v6h6M8 13h8M8 17h5"/>',
    scale: '<path d="M12 3v18M5 7h14"/><path d="M7 7 3 15h8L7 7zM17 7l-4 8h8l-4-8z"/>',
    app: '<rect x="3" y="3" width="7" height="7" rx="1.5"/><rect x="14" y="3" width="7" height="7" rx="1.5"/><rect x="3" y="14" width="7" height="7" rx="1.5"/><rect x="14" y="14" width="7" height="7" rx="1.5"/>',
    menu: '<path d="M4 6h16M4 12h16M4 18h16"/>',
    info: '<circle cx="12" cy="12" r="9"/><path d="M12 16v-4M12 8h.01"/>',
    close: '<path d="M18 6 6 18M6 6l12 12"/>',
    check: '<path d="m5 13 4 4L19 7"/>',
    user: '<circle cx="12" cy="8" r="4"/><path d="M4 21a8 8 0 0 1 16 0"/>',
    logout: '<path d="M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4"/><path d="m16 17 5-5-5-5M21 12H9"/>',
    tabs: '<rect x="3" y="6" width="18" height="14" rx="2"/><path d="M3 10h18M8 6V4M14 6V4"/>'
  };

  /* ------------------------------ 工具函数 ------------------------------ */
  function icon(name, cls) {
    var body = ICONS[name] || ICONS.doc;
    return '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" ' +
      'stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"' + (cls ? ' class="' + cls + '"' : '') + '>' + body + '</svg>';
  }

  function el(tag, cls, html) {
    var node = document.createElement(tag);
    if (cls) node.className = cls;
    if (html !== undefined) node.innerHTML = html;
    return node;
  }

  function pageHref(key) { return ROOT + 'pages/' + key + '.html'; }

  function readJSON(id, fallback) {
    var node = document.getElementById(id);
    if (!node) return fallback;
    try { return JSON.parse(node.textContent); } catch (e) { return fallback; }
  }

  /* ------------------------------ 侧边栏 ------------------------------ */
  function renderSidebar() {
    var host = document.getElementById('sidebar');
    if (!host) return;
    var html = '<div class="brand"><span class="brand-badge">DH</span>' +
      '<span class="brand-text">数据中心平台<span class="brand-sub">DATAHUB · v1.0</span></span></div>' +
      '<nav class="nav" aria-label="主导航">';
    NAV.forEach(function (group) {
      html += '<div class="nav-group"><div class="nav-group-title">' + group.name + '</div>';
      group.items.forEach(function (item) {
        var active = item.key === PAGE;
        html += '<a class="nav-item' + (active ? ' is-active' : '') + '" href="' + pageHref(item.key) + '"' +
          (active ? ' aria-current="page"' : '') + '>' + icon(item.icon) +
          '<span>' + item.label + '</span>' +
          (item.badge ? '<span class="nav-count">' + item.badge + '</span>' : '') + '</a>';
      });
      html += '</div>';
    });
    html += '</nav><div class="sidebar-foot"><b>演示环境</b><br>内置 Mock ERP 数据源<br>原型版本 P1 · 2026-12</div>';
    host.innerHTML = html;
  }

  /* ------------------------------ 顶栏 ------------------------------ */
  function renderTopbar() {
    var host = document.getElementById('topbar');
    if (!host) return;
    host.innerHTML =
      '<button class="icon-btn" id="rail-toggle" type="button" aria-label="折叠或展开侧栏">' + icon('menu') + '</button>' +
      '<div class="crumbs"><span>数据中心平台</span><span class="sep">/</span><strong>' + (TITLES[PAGE] || '原型') + '</strong></div>' +
      '<div class="spacer"></div>' +
      '<span class="prototype-chip"><i></i>原型演示 · 静态数据</span>' +
      '<button class="icon-btn" id="navmode-toggle" type="button" aria-label="切换导航模式" title="切换面包屑 / 页签">' + icon('tabs') + '</button>' +
      '<button class="btn btn-sm" id="spec-toggle" type="button">' + icon('info') + '页面说明</button>' +
      '<div class="user-chip" id="user-chip" role="button" tabindex="0" aria-haspopup="menu" aria-expanded="false">' +
      '<span class="avatar">管</span><span class="user-meta"><b>系统管理员</b><span>星智制造集团</span></span></div>';

    var chip = document.getElementById('user-chip');
    var menu = el('div', 'modal');
    menu.style.cssText = 'width:180px;top:60px;right:20px;left:auto;transform:none;padding:5px';
    menu.setAttribute('role', 'menu');
    menu.innerHTML =
      '<a href="' + pageHref('profile') + '" role="menuitem" style="display:block;padding:7px 10px;border-radius:6px;color:var(--c-text);font-size:12.5px;text-decoration:none">个人中心</a>' +
      '<a href="' + ROOT + 'index.html" role="menuitem" style="display:block;padding:7px 10px;border-radius:6px;color:var(--c-text);font-size:12.5px;text-decoration:none">原型总览</a>' +
      '<button type="button" role="menuitem" id="fake-logout" style="display:block;width:100%;text-align:left;padding:7px 10px;border-radius:6px;border:0;background:none;color:var(--c-danger);font-size:12.5px;cursor:pointer">退出登录</button>';
    document.body.appendChild(menu);

    function toggleMenu(open) {
      var show = open === undefined ? !menu.classList.contains('is-open') : open;
      menu.classList.toggle('is-open', show);
      chip.setAttribute('aria-expanded', show ? 'true' : 'false');
    }
    chip.addEventListener('click', function (e) { e.stopPropagation(); toggleMenu(); });
    chip.addEventListener('keydown', function (e) {
      if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); toggleMenu(); }
    });
    document.addEventListener('click', function () { toggleMenu(false); });
    menu.addEventListener('click', function (e) { e.stopPropagation(); });
    document.getElementById('fake-logout').addEventListener('click', function () {
      location.href = ROOT + 'pages/login.html';
    });

    document.getElementById('rail-toggle').addEventListener('click', function () {
      var rail = !document.body.classList.contains('rail');
      document.body.classList.toggle('rail', rail);
      try { localStorage.setItem('proto.rail', rail ? '1' : '0'); } catch (e) { /* 忽略 */ }
    });
    document.getElementById('navmode-toggle').addEventListener('click', function () {
      var next = navMode() === 'tabs' ? 'breadcrumb' : 'tabs';
      setNavMode(next);
      toast('导航模式已切换为「' + (next === 'tabs' ? 'Tab 标签页' : '面包屑') + '」', 'info');
    });
    document.getElementById('spec-toggle').addEventListener('click', function () { openSpec(); });
  }

  /* ------------------------------ 页签栏 ------------------------------ */
  function navMode() {
    try { return localStorage.getItem('datahub.navMode') === 'tabs' ? 'tabs' : 'breadcrumb'; }
    catch (e) { return 'breadcrumb'; }
  }

  function setNavMode(mode) {
    try { localStorage.setItem('datahub.navMode', mode); } catch (e) { /* 忽略 */ }
    renderTabs();
  }

  function openedTabs() {
    var tabs = readJSON('tabs-seed', null);
    var stored = null;
    try { stored = JSON.parse(localStorage.getItem('proto.tabs') || 'null'); } catch (e) { stored = null; }
    var list = stored || (tabs || []);
    return list.filter(function (t) { return TITLES[t]; });
  }

  function saveTabs(keys) {
    try { localStorage.setItem('proto.tabs', JSON.stringify(keys)); } catch (e) { /* 忽略 */ }
  }

  function renderTabs() {
    var host = document.getElementById('tabsbar');
    if (!host) return;
    if (navMode() !== 'tabs' || IS_LOGIN) { host.innerHTML = ''; host.hidden = true; return; }
    host.hidden = false;

    var keys = openedTabs().slice();
    if (keys.indexOf(PAGE) < 0) keys.push(PAGE);
    saveTabs(keys);

    var html = '<div class="row" style="gap:2px;overflow-x:auto">';
    keys.forEach(function (key) {
      html += '<div class="tab' + (key === PAGE ? ' is-active' : '') + '">' +
        '<a href="' + pageHref(key) + '"' + (key === PAGE ? ' aria-current="page"' : '') + '>' + TITLES[key] + '</a>' +
        '<button class="tab-x" type="button" data-tab-close="' + key + '" aria-label="关闭 ' + TITLES[key] + ' 页签">' + icon('close') + '</button></div>';
    });
    html += '</div><div class="spacer"></div>' +
      '<button class="btn btn-sm btn-ghost" type="button" data-tabs-action="others">关闭其他</button>' +
      '<button class="btn btn-sm btn-ghost" type="button" data-tabs-action="all">关闭所有</button>';
    host.innerHTML = html;

    host.querySelectorAll('[data-tab-close]').forEach(function (btn) {
      btn.addEventListener('click', function (e) {
        e.preventDefault();
        var key = btn.getAttribute('data-tab-close');
        var list = openedTabs().filter(function (k) { return k !== key; });
        if (!list.length) list = [PAGE === key ? 'users' : PAGE];
        saveTabs(list);
        if (key === PAGE) location.href = pageHref(list[0]);
        else renderTabs();
      });
    });
    host.querySelectorAll('[data-tabs-action]').forEach(function (btn) {
      btn.addEventListener('click', function () {
        var action = btn.getAttribute('data-tabs-action');
        var list = action === 'all' ? ['users'] : [PAGE];
        saveTabs(list);
        if (action === 'all') { location.href = pageHref('users'); return; }
        renderTabs();
        toast('已关闭其他页签', 'info');
      });
    });
  }

  /* ------------------------------ 遮罩 ------------------------------ */
  var scrim = null;
  function ensureScrim() {
    if (!scrim) {
      scrim = el('div', 'scrim');
      scrim.id = 'scrim';
      scrim.addEventListener('click', closeTop);
      document.body.appendChild(scrim);
    }
    return scrim;
  }

  function syncScrim() {
    var any = document.querySelector('.drawer.is-open, .spec-panel.is-open, .modal.is-open');
    ensureScrim().classList.toggle('is-open', !!any);
  }

  function closeTop() {
    var panels = Array.prototype.slice.call(
      document.querySelectorAll('.modal.is-open, .spec-panel.is-open, .drawer.is-open'));
    var top = panels[panels.length - 1];
    if (top) closePanel(top);
  }

  function closePanel(node) {
    node.classList.remove('is-open');
    node.dispatchEvent(new CustomEvent('panel:closed'));
    syncScrim();
  }

  function openPanel(node) {
    node.classList.add('is-open');
    syncScrim();
    var focusTarget = node.querySelector('input, select, textarea, button');
    if (focusTarget) setTimeout(function () { focusTarget.focus(); }, 120);
  }

  /* ------------------------------ 抽屉 / 弹窗 ------------------------------ */
  /* 方案 A：表格行的「详情」改为行内展开，不再用覆盖式抽屉 */
  function closeInlineDetail() {
    document.querySelectorAll('tr.detail-row').forEach(function (n) { n.remove(); });
    document.querySelectorAll('tr.is-selected').forEach(function (n) { n.classList.remove('is-selected'); });
  }

  function toggleInlineDetail(row, panel) {
    var next = row.nextElementSibling;
    if (next && next.classList.contains('detail-row')) {
      closeInlineDetail();
      return;
    }
    closeInlineDetail();

    var cols = row.children.length;
    var tr = el('tr', 'detail-row');
    var td = document.createElement('td');
    td.colSpan = cols;

    var wrap = el('div', 'inline-detail');
    var bar = el('div', 'inline-detail-bar',
      '<span class="small dim">' + (panel.querySelector('.drawer-head h2') ? panel.querySelector('.drawer-head h2').textContent : '明细预览') + '</span>' +
      '<button class="link-btn" type="button" data-inline-close>收起</button>');
    var body = panel.querySelector('.drawer-body');
    var content = el('div', 'inline-detail-body');
    if (body) content.innerHTML = body.innerHTML;

    wrap.appendChild(bar);
    wrap.appendChild(content);
    td.appendChild(wrap);
    tr.appendChild(td);
    row.parentNode.insertBefore(tr, row.nextSibling);
    row.classList.add('is-selected');

    bar.querySelector('[data-inline-close]').addEventListener('click', closeInlineDetail);
    document.querySelectorAll('.drawer.is-open, .spec-panel.is-open, .modal.is-open').forEach(closePanel);
  }

  function initOverlays() {
    document.querySelectorAll('[data-open]').forEach(function (trigger) {
      trigger.addEventListener('click', function (e) {
        e.preventDefault();
        var id = trigger.getAttribute('data-open');
        var panel = document.getElementById(id);
        if (!panel) return;
        var row = trigger.closest('tr');
        if (row && row.closest('table.table') && panel.classList.contains('drawer') &&
            trigger.textContent.indexOf('详情') >= 0) {
          toggleInlineDetail(row, panel);
          return;
        }
        document.querySelectorAll('.drawer.is-open, .spec-panel.is-open, .modal.is-open').forEach(closePanel);
        openPanel(panel);
      });
    });

    document.querySelectorAll('[data-close]').forEach(function (btn) {
      btn.addEventListener('click', function (e) {
        e.preventDefault();
        var closest = btn.closest('.drawer, .modal, .spec-panel');
        if (closest) closePanel(closest);
      });
    });

    /* 抽屉底部保存：提示并关闭 */
    document.querySelectorAll('[data-save]').forEach(function (btn) {
      btn.addEventListener('click', function () {
        var msg = btn.getAttribute('data-save') || '保存成功';
        var closest = btn.closest('.drawer, .modal');
        if (closest) closePanel(closest);
        toast(msg, 'ok');
      });
    });

    /* 通用 Toast 按钮 */
    document.querySelectorAll('[data-toast]').forEach(function (btn) {
      btn.addEventListener('click', function () {
        toast(btn.getAttribute('data-toast'), btn.getAttribute('data-toast-type') || 'ok');
      });
    });

    /* 确认弹窗 */
    document.querySelectorAll('[data-confirm]').forEach(function (btn) {
      btn.addEventListener('click', function () {
        var text = btn.getAttribute('data-confirm');
        var okText = btn.getAttribute('data-confirm-ok') || '确认删除';
        openConfirm(text, okText);
      });
    });

    /* 开关 */
    document.querySelectorAll('.switch').forEach(function (sw) {
      sw.addEventListener('click', function () {
        var next = sw.getAttribute('aria-checked') !== 'true';
        sw.setAttribute('aria-checked', next ? 'true' : 'false');
        var label = sw.getAttribute('data-switch-label');
        if (label) toast(label + (next ? '：已启用' : '：已停用'), next ? 'ok' : 'info');
      });
    });

    document.addEventListener('keydown', function (e) {
      if (e.key === 'Escape') closeTop();
    });
  }

  function openConfirm(text, okText) {
    var modal = document.getElementById('confirm-modal');
    if (!modal) {
      modal = el('div', 'modal');
      modal.id = 'confirm-modal';
      modal.setAttribute('role', 'alertdialog');
      modal.setAttribute('aria-modal', 'true');
      modal.innerHTML =
        '<div class="modal-head">操作确认</div>' +
        '<div class="modal-body"><div class="danger-note">' + icon('alert') + '<span id="confirm-text"></span></div></div>' +
        '<div class="modal-foot"><button class="btn" type="button" data-close>取消</button>' +
        '<button class="btn btn-danger" type="button" id="confirm-ok"></button></div>';
      document.body.appendChild(modal);
      modal.querySelectorAll('[data-close]').forEach(function (b) {
        b.addEventListener('click', function () { closePanel(modal); });
      });
    }
    modal.querySelector('#confirm-text').textContent = text;
    var ok = modal.querySelector('#confirm-ok');
    ok.textContent = okText;
    ok.onclick = function () {
      closePanel(modal);
      toast('操作已执行（原型演示，未写入数据）', 'ok');
    };
    openPanel(modal);
  }

  var toastHost = null;
  function toast(text, type) {
    if (!toastHost) {
      toastHost = el('div', 'toast-host');
      toastHost.setAttribute('role', 'status');
      toastHost.setAttribute('aria-live', 'polite');
      document.body.appendChild(toastHost);
    }
    var node = el('div', 'toast' + (type === 'err' ? ' is-err' : type === 'info' ? ' is-info' : ''),
      icon(type === 'err' ? 'alert' : type === 'info' ? 'info' : 'check') + '<span>' + text + '</span>');
    toastHost.appendChild(node);
    setTimeout(function () {
      node.style.opacity = '0';
      node.style.transform = 'translateY(-6px)';
      node.style.transition = 'opacity .2s, transform .2s';
      setTimeout(function () { node.remove(); }, 220);
    }, 2400);
  }

  /* ------------------------------ 页面说明面板 ------------------------------ */
  function openSpec() {
    var panel = document.getElementById('spec-panel');
    if (!panel) return;
    document.querySelectorAll('.drawer.is-open, .spec-panel.is-open, .modal.is-open').forEach(closePanel);
    openPanel(panel);
  }

  function renderSpec() {
    var meta = readJSON('page-meta', null);
    if (!meta) return;
    var panel = el('aside', 'spec-panel');
    panel.id = 'spec-panel';
    panel.setAttribute('aria-label', '页面说明');
    panel.innerHTML =
      '<div class="spec-head">' + icon('info') + '<h2>页面说明 · ' + (meta.title || TITLES[PAGE] || '') + '</h2>' +
      '<button class="icon-btn" type="button" data-close aria-label="关闭说明" style="margin-left:auto">' + icon('close') + '</button></div>' +
      '<div class="spec-body">' +
      (meta.purpose ? '<div class="spec-section"><h3>页面目标</h3><p style="font-size:12.5px;line-height:1.75;color:var(--c-text-2)">' + meta.purpose + '</p></div>' : '') +
      '<div class="spec-section"><h3>页面信息</h3><dl class="spec-kv">' +
      '<dt>路由</dt><dd><span class="code-inline">' + (meta.route || '/') + '</span></dd>' +
      '<dt>权限</dt><dd>' + ((meta.perms || []).length ? (meta.perms || []).map(function (p) { return '<span class="chip">' + p + '</span>'; }).join(' ') : '登录可见') + '</dd>' +
      '<dt>接口</dt><dd>' + ((meta.apis || []).length ? (meta.apis || []).map(function (p) { return '<span class="chip">' + p + '</span>'; }).join(' ') : '—') + '</dd>' +
      '</dl></div>' +
      ((meta.interactions || []).length ? '<div class="spec-section"><h3>交互与反馈</h3><div class="spec-flow">' +
        meta.interactions.map(function (it) {
          return '<div class="spec-flow-item"><b>' + it.trigger + '</b><span>' + it.result + '</span></div>';
        }).join('') + '</div></div>' : '') +
      ((meta.states || []).length ? '<div class="spec-section"><h3>状态与规则</h3><ul class="spec-list">' +
        meta.states.map(function (s) { return '<li>' + s + '</li>'; }).join('') + '</ul></div>' : '') +
      ((meta.notes || []).length ? '<div class="spec-section"><h3>迁移提示</h3><ul class="spec-list">' +
        meta.notes.map(function (s) { return '<li>' + s + '</li>'; }).join('') + '</ul></div>' : '') +
      '</div>';
    document.body.appendChild(panel);
    panel.querySelectorAll('[data-close]').forEach(function (b) {
      b.addEventListener('click', function () { closePanel(panel); });
    });
  }

  /* ------------------------------ 表格过滤 ------------------------------ */
  function initFilters() {
    document.querySelectorAll('[data-table-scope]').forEach(function (scope) {
      var table = scope.querySelector('[data-table]');
      if (!table) return;
      var tbody = table.tBodies[0];
      var rows = Array.prototype.slice.call(tbody.rows);
      var inputs = scope.querySelectorAll('[data-filter]');
      var countNodes = scope.querySelectorAll('[data-count]');

      function apply() {
        var text = [];
        var statuses = [];
        inputs.forEach(function (node) {
          var value = (node.value || '').trim();
          if (!value) return;
          if (node.getAttribute('data-filter') === 'status') statuses.push(value);
          else text.push(value.toLowerCase());
        });
        var visible = 0;
        rows.forEach(function (row) {
          if (row.classList.contains('filter-empty')) return;
          var haystack = (row.textContent || '').toLowerCase();
          var rowStatus = (row.getAttribute('data-status') || '').split(/\s+/);
          var okText = text.every(function (t) { return haystack.indexOf(t) >= 0; });
          var okStatus = statuses.every(function (s) { return rowStatus.indexOf(s) >= 0; });
          var show = okText && okStatus;
          row.hidden = !show;
          if (show) visible++;
        });
        countNodes.forEach(function (node) { node.textContent = visible; });
        var empty = tbody.querySelector('.filter-empty');
        if (!visible && rows.length) {
          if (!empty) {
            empty = el('tr', 'filter-empty');
            empty.innerHTML = '<td colspan="20"><div class="empty">' + icon('database') +
              '<p>没有符合筛选条件的数据，请调整关键字或状态</p></div></td>';
            tbody.appendChild(empty);
          }
          empty.hidden = false;
        } else if (empty) {
          empty.hidden = true;
        }
      }

      inputs.forEach(function (node) {
        node.addEventListener(node.tagName === 'SELECT' ? 'change' : 'input', apply);
      });
      scope.querySelectorAll('[data-reset]').forEach(function (btn) {
        btn.addEventListener('click', function () {
          inputs.forEach(function (node) { node.value = ''; });
          apply();
        });
      });
      apply();
    });
  }

  /* ------------------------------ 页签组件 ------------------------------ */
  function initTabs() {
    document.querySelectorAll('[data-tabs]').forEach(function (group) {
      var buttons = group.querySelectorAll('[data-tab]');
      buttons.forEach(function (btn) {
        btn.addEventListener('click', function () {
          var target = btn.getAttribute('data-tab');
          buttons.forEach(function (b) {
            var on = b === btn;
            b.classList.toggle('is-active', on);
            b.setAttribute('aria-selected', on ? 'true' : 'false');
          });
          document.querySelectorAll('[data-panel-group="' + group.getAttribute('data-tabs') + '"] [data-panel]').forEach(function (p) {
            p.hidden = p.getAttribute('data-panel') !== target;
          });
        });
      });
    });
  }

  /* ------------------------------ 登录页 ------------------------------ */
  function initLogin() {
    var form = document.getElementById('login-form');
    if (!form) return;
    var codeNode = document.getElementById('captcha-code');
    function refresh() {
      var chars = 'ABCDEFGHJKLMNPQRSTUVWXY3456789';
      var out = '';
      for (var i = 0; i < 4; i++) out += chars.charAt(Math.floor(Math.random() * chars.length));
      if (codeNode) codeNode.textContent = out;
    }
    refresh();
    if (codeNode) codeNode.addEventListener('click', refresh);

    form.addEventListener('submit', function (e) {
      e.preventDefault();
      var user = document.getElementById('login-user').value.trim();
      var pwd = document.getElementById('login-pwd').value;
      var captcha = document.getElementById('login-captcha').value.trim();
      var error = document.getElementById('login-error');
      if (!user || !pwd) {
        error.textContent = '请输入账号与密码';
        error.classList.add('is-show');
        return;
      }
      if (captcha && codeNode && captcha.toUpperCase() !== codeNode.textContent) {
        error.textContent = '验证码不正确，请重新输入';
        error.classList.add('is-show');
        refresh();
        return;
      }
      error.classList.remove('is-show');
      var btn = document.getElementById('login-submit');
      btn.disabled = true;
      btn.textContent = '登录中…';
      setTimeout(function () { location.href = ROOT + 'pages/users.html'; }, 500);
    });
  }

  /* ------------------------------ 初始化 ------------------------------ */
  document.addEventListener('DOMContentLoaded', function () {
    if (IS_LOGIN) {
      initLogin();
      return;
    }
    try { if (localStorage.getItem('proto.rail') === '1') document.body.classList.add('rail'); } catch (e) { /* 忽略 */ }
    renderSidebar();
    renderTopbar();
    renderTabs();
    renderSpec();
    initOverlays();
    initFilters();
    initTabs();
    initSwitches();
    initNavModeControls();
  });

  function initSwitches() { /* 开关交互已在 initOverlays 中绑定 */ }

  function initNavModeControls() {
    document.querySelectorAll('[data-navmode]').forEach(function (btn) {
      btn.addEventListener('click', function () {
        var mode = btn.getAttribute('data-navmode');
        setNavMode(mode);
        document.querySelectorAll('[data-navmode]').forEach(function (b) {
          b.classList.toggle('is-active', b === btn);
        });
        toast('已切换为「' + (mode === 'tabs' ? 'Tab 标签页' : '面包屑') + '」，刷新后保持', 'ok');
      });
    });
    var current = navMode();
    document.querySelectorAll('[data-navmode]').forEach(function (b) {
      b.classList.toggle('is-active', b.getAttribute('data-navmode') === current);
    });
  }

  window.proto = { toast: toast, setNavMode: setNavMode, navMode: navMode, icon: icon };
})();
