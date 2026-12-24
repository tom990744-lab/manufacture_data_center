/* 数据中心管理平台 · 前端应用（Vue 3 + Ant Design Vue 4，无构建） */
(function () {
  'use strict';

  const API_BASE = '/api/v1';
  const TOKEN_KEY = 'datahub.token';
  const REFRESH_KEY = 'datahub.refresh';
  const USER_KEY = 'datahub.user';

  const A = window.antd;
  const h = Vue.h;

  const NAV_GROUPS = [
    { name: '系统管理', items: [
      { key: 'users', label: '用户管理', perm: 'user:view', icon: 'user' },
      { key: 'roles', label: '角色管理', perm: 'role:view', icon: 'shield' },
      { key: 'permissions', label: '权限管理', perm: 'permission:view', icon: 'key' },
      { key: 'orgs', label: '组织管理', perm: 'org:view', icon: 'org' },
      { key: 'audit', label: '审计日志', perm: 'auditlog:view', icon: 'clipboard' },
      { key: 'settings', label: '系统设置', perm: '', icon: 'gear' }
    ]},
    { name: '数据接入', items: [
      { key: 'connectors', label: '数据源管理', perm: 'connector:view', icon: 'database' },
      { key: 'mappings', label: '字段映射', perm: 'mapping:view', icon: 'plug' }
    ]},
    { name: '主数据', items: [
      { key: 'mdmCodes', label: '编码映射', perm: 'mdm:view', icon: 'hash' },
      { key: 'mdmMaster', label: '主数据查询', perm: 'mdm:view', icon: 'grid' }
    ]},
    { name: '调度中心', items: [
      { key: 'syncJobs', label: '同步任务', perm: 'syncjob:view', icon: 'clock' },
      { key: 'batches', label: '批次日志', perm: 'synclog:view', icon: 'list' },
      { key: 'errors', label: '同步异常', perm: 'synclog:view', icon: 'alert' }
    ]},
    { name: '数据中心', items: [
      { key: 'orders', label: '标准单据', perm: 'standarddata:view', icon: 'doc' },
      { key: 'reconcile', label: '业财对账', perm: 'reconcile:view', icon: 'chart' }
    ]},
    { name: '数据服务', items: [
      { key: 'apps', label: '应用授权', perm: 'app:view', icon: 'calendar' }
    ]}
  ];

  /* ---------- 内联图标（1.8 描边，随文字颜色；与设计稿同一套路径） ---------- */
  const ICONS = {
    user: '<path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2"/><circle cx="9" cy="7" r="4"/>',
    shield: '<path d="M12 2 4 6v6c0 5 3.4 8.5 8 10 4.6-1.5 8-5 8-10V6z"/>',
    key: '<circle cx="8" cy="15" r="4"/><path d="m10.9 12.1 8-8 2 2-2 2 2 2-2 2-2-2-2.9 2.9"/>',
    org: '<rect x="4" y="3" width="16" height="6" rx="1.5"/><path d="M12 9v3M7.5 12h9M7.5 12v3M16.5 12v3"/><rect x="4" y="15" width="7" height="6" rx="1.5"/><rect x="13" y="15" width="7" height="6" rx="1.5"/>',
    clipboard: '<rect x="5" y="4" width="14" height="17" rx="2"/><path d="M9 4V2.5h6V4"/><path d="m9 12 2 2 4-4"/>',
    gear: '<circle cx="12" cy="12" r="3"/><path d="M12 2v3M12 19v3M2 12h3M19 12h3M4.9 4.9 7 7M17 17l2.1 2.1M19.1 4.9 17 7M7 17l-2.1 2.1"/>',
    database: '<ellipse cx="12" cy="5" rx="8" ry="3"/><path d="M4 5v14c0 1.7 3.6 3 8 3s8-1.3 8-3V5"/><path d="M4 12c0 1.7 3.6 3 8 3s8-1.3 8-3"/>',
    plug: '<path d="M4 6h16M4 12h10M4 18h7"/><circle cx="18" cy="16" r="3"/>',
    hash: '<path d="M4 9h16M4 15h16M10 3 8 21M16 3l-2 18"/>',
    grid: '<rect x="3" y="3" width="7" height="7" rx="1.5"/><rect x="14" y="3" width="7" height="7" rx="1.5"/><rect x="3" y="14" width="7" height="7" rx="1.5"/><rect x="14" y="14" width="7" height="7" rx="1.5"/>',
    clock: '<circle cx="12" cy="12" r="9"/><path d="M12 7v5l3 2"/>',
    list: '<path d="M4 7h16M4 12h16M4 17h10"/>',
    alert: '<path d="M12 9v4M12 17h.01"/><path d="M10.3 3.9 2.4 18a2 2 0 0 0 1.7 3h15.8a2 2 0 0 0 1.7-3L13.7 3.9a2 2 0 0 0-3.4 0z"/>',
    doc: '<path d="M5 3h9l5 5v13H5z"/><path d="M14 3v5h5"/><path d="M8 13h8M8 17h5"/>',
    chart: '<path d="M3 17l5-6 4 3 5-7 4 4"/>',
    calendar: '<rect x="3" y="4" width="18" height="16" rx="2"/><path d="M8 2v4M16 2v4M3 10h18"/>',
    search: '<circle cx="11" cy="11" r="7"/><path d="m20 20-3.5-3.5"/>',
    bell: '<path d="M18 8a6 6 0 1 0-12 0c0 7-3 7-3 9h18c0-2-3-2-3-9"/><path d="M10 21a2 2 0 0 0 4 0"/>',
    menu: '<path d="M3 5h18M3 12h18M3 19h18"/>',
    plus: '<path d="M12 5v14M5 12h14"/>',
    download: '<path d="M12 3v12m0 0 4-4m-4 4-4-4"/><path d="M4 19h16"/>',
    refresh: '<path d="M20 11a8 8 0 1 0-2.3 5.7"/><path d="M20 5v6h-6"/>',
    play: '<path d="M6 4l14 8-14 8z"/>',
    check: '<path d="M20 6 9 17l-5-5"/>',
    box: '<path d="M21 8 12 3 3 8v8l9 5 9-5z"/><path d="m3 8 9 5 9-5M12 13v8"/>',
    users: '<path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2"/><circle cx="9" cy="7" r="4"/><path d="M22 21v-2a4 4 0 0 0-3-3.9"/><path d="M16 3.1a4 4 0 0 1 0 7.8"/>'
  };

  const TITLES = {
    users: '用户管理', roles: '角色管理', permissions: '权限管理', orgs: '组织管理', audit: '审计日志',
    connectors: '数据源管理', mappings: '字段映射', mdmCodes: '主数据编码映射', mdmMaster: '主数据查询',
    syncJobs: '同步任务', batches: '批次日志', errors: '同步异常', orders: '标准单据',
    reconcile: '业财对账', apps: '应用授权', profile: '个人中心', settings: '系统设置'
  };

  /* 页头描述：说明这一屏在业务里的位置与数据口径 */
  const DESCS = {
    users: '平台账号、所属组织与角色归属，支持启停用与密码重置。',
    roles: '按岗位维护角色与权限组合，可配置数据范围与菜单可见性。',
    permissions: '菜单、接口与按钮权限码，按模块分组只读展示。',
    orgs: '组织树与 ERP 组织编码对照，作为数据范围的划分依据。',
    audit: '登录、配置变更与数据导出的操作流水，保留 TraceId 便于回溯。',
    connectors: '金蝶云星空与用友 U9 的连接器配置，凭证以密钥引用方式保存。',
    mappings: '源字段到标准字段的映射规则，支持版本发布与在线试算。',
    mdmCodes: '多源编码到标准主数据编码的归一结果，冲突项需人工仲裁后生效。',
    mdmMaster: '物料、往来单位与员工的标准化主数据视图，向下游应用提供受控查询。',
    syncJobs: '增量抽取任务的调度配置，按水位线驱动分页拉取。',
    batches: '每次抽取的执行批次、耗时与成功失败计数，可按批次追查异常。',
    errors: '抽取与入库失败的行级明细，支持按批次重试。',
    orders: '7 类单据（销售、采购、出入库、应收应付、凭证）的统一视图，主表与明细均已完成标准化转换。',
    reconcile: '业务单据与财务凭证按订单号 + 组织 + 期间比对，输出已匹配与差异项。',
    apps: '下游应用的 AppKey、订阅主题与推送日志管理。',
    settings: '内容区导航模式等本地偏好设置，保存后即时生效。',
    profile: '账号资料、角色权限与密码维护。'
  };

  const OBJECT_TYPES = ['MATERIAL', 'PARTNER', 'ORG', 'EMPLOYEE', 'CUSTOMER', 'SUPPLIER', 'UNIT'];
  /* 权限码前缀 → 所属菜单节点（权限表无 parent_id，按业务归属挂到菜单树） */
  const PERM_PARENT = {
    user: 'menu:user', role: 'menu:role', permission: 'menu:permission', org: 'menu:org',
    auditlog: 'menu:auditlog', connector: 'menu:connector', mapping: 'menu:field_mapping',
    mdm: 'menu:mdm_mapping', syncjob: 'menu:syncjob', synclog: 'menu:synclog',
    standarddata: 'menu:standard_order', reconcile: 'menu:reconcile', app: 'menu:app'
  };
  const BUSINESS_OBJECTS = ['MATERIAL', 'PARTNER', 'ORG', 'EMPLOYEE', 'SALES_ORDER', 'PURCHASE_ORDER',
    'STOCK_BILL', 'FINANCE_BILL'];

  function emptyPage(size) {
    return { items: [], total: 0, pageIndex: 1, pageSize: size || 20 };
  }

  /* ---------- 渲染小工具（供表格列使用） ---------- */
  function tag(color, text, style) {
    return h(A.Tag, { color: color || 'default', style: style || 'margin:0' }, () => (text === undefined || text === null || text === '' ? '—' : String(text)));
  }
  function dash(v) {
    return v === undefined || v === null || v === '' ? '—' : v;
  }
  function mono(v) { return h('span', { class: 'mono' }, dash(v)); }
  function smallMuted(v) { return h('span', { class: 'small muted' }, dash(v)); }
  function chip(v) { return h('span', { class: 'code-chip' }, dash(v)); }
  function twoLine(a, b) {
    return h('div', [h('div', dash(a)), h('div', { class: 'mono small muted' }, dash(b))]);
  }
  function actionButtons(defs) {
    const nodes = defs.filter(d => d && d.show !== false).map(d => h(A.Button, {
      type: d.type || 'link', size: 'small', danger: !!d.danger, disabled: !!d.disabled,
      onClick: () => d.run()
    }, () => d.text));
    return nodes.length ? nodes : [h('span', { class: 'muted' }, '—')];
  }

  window.createDataHubApp = function () {
    return {
      data() {
        return {
          token: localStorage.getItem(TOKEN_KEY) || '',
          refreshToken: localStorage.getItem(REFRESH_KEY) || '',
          user: JSON.parse(localStorage.getItem(USER_KEY) || '{}'),
          perms: [],
          captcha: { enabled: true, image: '', id: '' },
          loginForm: { userName: 'admin', password: 'Admin@12345', captcha: '' },
          logging: false,
          loginError: '',
          page: 'users',
          navSearch: '',
          collapsed: false,
          viewportH: window.innerHeight,
          navMode: localStorage.getItem('datahub.navMode') || 'breadcrumb',
          openedTabs: [],
          tabCtx: { visible: false, x: 0, y: 0, key: '' },
          navGroups: NAV_GROUPS,
          // 视觉令牌：对齐设计稿方案 A（高密度工作台 · navy #0F172A / accent #0369A1）
          theme: {
            token: {
              colorPrimary: '#0369A1',
              colorInfo: '#0369A1',
              colorSuccess: '#047857',
              colorWarning: '#B45309',
              colorError: '#DC2626',
              colorLink: '#0369A1',
              colorText: '#0F172A',
              colorTextSecondary: '#475569',
              colorTextTertiary: '#7C8AA0',
              colorTextQuaternary: '#94A3B8',
              colorBgLayout: '#F4F6F9',
              colorBgContainer: '#FFFFFF',
              colorBorder: '#CBD5E1',
              colorBorderSecondary: '#E2E8F0',
              colorFillAlter: '#F8FAFC',
              colorFillSecondary: '#F1F5F9',
              colorSuccessBg: '#ECFDF5',
              colorSuccessBorder: '#A7F3D0',
              colorWarningBg: '#FFFBEB',
              colorWarningBorder: '#FDE68A',
              colorErrorBg: '#FEF2F2',
              colorErrorBorder: '#FECACA',
              colorInfoBg: '#F0F9FF',
              colorInfoBorder: '#BAE6FD',
              borderRadius: 6,
              borderRadiusSM: 5,
              borderRadiusLG: 8,
              fontSize: 13,
              controlHeight: 32,
              fontFamily: '"Noto Sans SC","Source Han Sans SC","PingFang SC","Microsoft YaHei",system-ui,-apple-system,"Segoe UI",sans-serif',
              boxShadow: '0 1px 2px rgba(15,23,42,.05)',
              boxShadowSecondary: '0 1px 2px rgba(15,23,42,.04), 0 10px 28px rgba(15,23,42,.08)'
            },
            components: {
              Layout: { headerBg: '#FFFFFF', siderBg: '#0F172A', bodyBg: '#F4F6F9', headerHeight: 56, headerPadding: '0 20px' },
              Menu: {
                darkItemBg: 'transparent',
                darkSubMenuItemBg: 'transparent',
                darkItemColor: '#C7D2E1',
                darkItemHoverColor: '#FFFFFF',
                darkItemHoverBg: 'rgba(148,163,184,.12)',
                darkItemSelectedBg: 'rgba(14,165,233,.16)',
                darkItemSelectedColor: '#FFFFFF',
                itemHeight: 34,
                itemMarginInline: 10,
                itemBorderRadius: 7
              },
              Card: { headerHeight: 46, headerFontSize: 13.5, paddingLG: 16 },
              Table: {
                headerBg: '#F8FAFC',
                headerColor: '#475569',
                headerSplitColor: '#E2E8F0',
                borderColor: '#E2E8F0',
                rowHoverBg: '#F8FAFC',
                cellPaddingBlock: 8,
                cellPaddingInline: 12,
                cellFontSize: 13,
                footerBg: '#FFFFFF'
              },
              Tabs: { inkBarColor: '#0369A1', itemSelectedColor: '#0369A1', itemColor: '#475569', horizontalItemPadding: '10px 14px' },
              Drawer: { footerPaddingBlock: 12, footerPaddingInline: 18 },
              Button: { primaryShadow: 'none', defaultShadow: 'none', fontWeight: 500 },
              Breadcrumb: { itemColor: '#7C8AA0', lastItemColor: '#0F172A', separatorColor: '#CBD5E1' }
            }
          },
          filters: {
            users: { keyword: '', status: '' },
            roles: { keyword: '' },
            audit: { module: '', action: '', result: '' },
            connectors: { systemType: '', keyword: '' },
            mappings: { sourceSystem: '', businessObject: '', keyword: '' },
            mdm: { objectType: '', keyword: '', conflictOnly: false },
            jobs: { keyword: '' },
            batches: { batchNo: '', status: '' },
            errors: { batchNo: '' },
            orders: { billType: '', sourceSystem: '', billNo: '' },
            reconcile: { period: '', matchStatus: '' },
            apps: { keyword: '' }
          },
          users: emptyPage(20),
          roles: emptyPage(200),
          permissions: { modules: [], items: [] },
          orgsFlat: [],
          audit: emptyPage(20),
          connectors: emptyPage(20),
          mappings: emptyPage(20),
          mappingMeta: { businessObjects: [], versions: [] },
          mdmMappings: emptyPage(20),
          mdmMeta: { objectTypes: OBJECT_TYPES, conflictCount: 0 },
          mdmSummary: null,
          mdmTab: 'materials',
          mdmKeyword: '',
          mdmRows: emptyPage(20),
          jobs: emptyPage(200),
          batches: emptyPage(20),
          errors: emptyPage(20),
          orders: emptyPage(20),
          reconcile: emptyPage(20),
          reconcileStats: {},
          apps: emptyPage(20),
          profile: {},
          pwd: { oldPassword: '', newPassword: '', confirm: '' },
          modal: null,
          batchDetail: null,
          orderDetail: null,
          permModal: null,
          scopeModal: null,
          subsModal: null,
          logsModal: null,
          previewModal: null,
          businessObjects: BUSINESS_OBJECTS,
          selectOptions: {
            status: [{ value: '', label: '全部状态' }, { value: 'ACTIVE', label: '启用' }, { value: 'DISABLED', label: '停用' }],
            orgStatus: [{ value: 'ACTIVE', label: '启用' }, { value: 'DISABLED', label: '停用' }],
            auditResult: [{ value: '', label: '全部结果' }, { value: 'SUCCESS', label: '成功' }, { value: 'FAILED', label: '失败' }],
            systemType: [{ value: '', label: '全部系统' }, { value: 'KINGDEE_CLOUD', label: '金蝶云星空' }, { value: 'U9_CLOUD', label: '用友 U9' }],
            systemTypeReq: [{ value: 'KINGDEE_CLOUD', label: '金蝶云星空' }, { value: 'U9_CLOUD', label: '用友 U9' }],
            batchStatus: [{ value: '', label: '全部状态' }, { value: 'RUNNING', label: 'RUNNING' }, { value: 'SUCCESS', label: 'SUCCESS' },
              { value: 'PARTIAL', label: 'PARTIAL' }, { value: 'FAILED', label: 'FAILED' }, { value: 'STOPPED', label: 'STOPPED' }],
            billType: [{ value: '', label: '全部类型' }, { value: 'SALES_ORDER', label: '销售订单' },
              { value: 'PURCHASE_ORDER', label: '采购订单' }, { value: 'OUTBOUND', label: '销售出库' },
              { value: 'INBOUND', label: '采购入库' }, { value: 'RECEIVABLE', label: '应收单' },
              { value: 'PAYABLE', label: '应付单' }, { value: 'VOUCHER', label: '凭证' }],
            orderSource: [{ value: '', label: '全部来源' }, { value: 'KINGDEE_CLOUD', label: '金蝶' }, { value: 'U9_CLOUD', label: 'U9' }],
            matchStatus: [{ value: '', label: '全部状态' }, { value: 'MATCHED', label: 'MATCHED' },
              { value: 'AMOUNT_DIFF', label: 'AMOUNT_DIFF' }, { value: 'MISSING_FIN', label: 'MISSING_FIN' },
              { value: 'MISSING_BIZ', label: 'MISSING_BIZ' }],
            scopeType: [{ value: 'ALL', label: '全部数据' }, { value: 'SELF', label: '本人所属组织' },
              { value: 'SELF_AND_CHILD', label: '本组织及下级' }, { value: 'CUSTOM', label: '自定义组织' }],
            topics: [{ value: 'STANDARD_ORDER', label: 'STANDARD_ORDER' }, { value: 'MASTER_DATA', label: 'MASTER_DATA' },
              { value: 'BATCH_STATUS', label: 'BATCH_STATUS' }]
          }
        };
      },

      computed: {
        currentTitle() { return TITLES[this.page] || '数据中心平台'; },
        currentDesc() { return DESCS[this.page] || ''; },
        userName() { return this.user.displayName || this.user.userName || '用户'; },
        userInitial() { return (this.user.displayName || this.user.userName || 'U').slice(0, 1); },
        visibleNavGroups() {
          return NAV_GROUPS
            .map(g => ({ name: g.name, items: g.items.filter(i => !i.perm || this.can(i.perm)) }))
            .filter(g => g.items.length);
        },
        /* 表格可视高度：随窗口高度自适应（扣除头部、工具栏、表头与分页） */
        tableY() {
          const offset = this.navMode === 'tabs' ? 344 : 300;
          return Math.max(220, this.viewportH - offset);
        },
        /* 权限树：菜单为父节点，接口/按钮按前缀挂到对应菜单，标题取 permName */
        permTree() {
          const rows = this.permissions.items || [];
          const menus = rows.filter(p => p.permType === 'MENU')
            .sort((a, b) => (a.sortNo || 0) - (b.sortNo || 0));
          const nodeByCode = {};
          const nodes = menus.map(m => {
            const node = { key: m.id, title: m.permName || m.resourcePath || m.permCode, children: [] };
            nodeByCode[m.permCode] = node;
            return node;
          });
          rows.filter(p => p.permType !== 'MENU')
            .sort((a, b) => (a.sortNo || 0) - (b.sortNo || 0))
            .forEach(p => {
              const prefix = (p.permCode || '').split(':')[0];
              const parent = nodeByCode[PERM_PARENT[prefix]];
              const node = { key: p.id, title: p.permName || p.resourcePath || p.permCode, isLeaf: true };
              if (parent) parent.children.push(node);
            });
          nodes.forEach(n => {
            if (!n.children.length) { delete n.children; n.isLeaf = true; }
          });
          return nodes;
        },
        modalFields() {
          if (!this.modal) return [];
          return (this.modal.fields || []).filter(f => !f.showIf || f.showIf(this.modal.model));
        },
        modalWidth() { return this.modal && this.modal.wide ? 900 : 640; },
        tableLocale() { return { emptyText: '暂无数据' }; },
        /* ---------- 表格列定义 ---------- */
        colUsers() {
          return [
            { title: '账号', dataIndex: 'userName', key: 'userName', width: 150, customRender: ({ text }) => mono(text) },
            { title: '姓名', dataIndex: 'displayName', key: 'displayName', width: 130 },
            { title: '所属组织', dataIndex: 'orgName', key: 'orgName', width: 160, customRender: ({ text }) => dash(text) },
            { title: '角色', key: 'roles', width: 200,
              customRender: ({ record }) => (record.roles || []).map(r => tag('blue', r.roleName, 'margin:0 4px 4px 0')) },
            { title: '状态', key: 'status', width: 90,
              customRender: ({ record }) => tag(record.status === 'ACTIVE' ? 'success' : 'default', record.status === 'ACTIVE' ? '启用' : '停用') },
            { title: '最近登录', key: 'lastLoginAt', width: 170, customRender: ({ record }) => smallMuted(this.fmt(record.lastLoginAt)) },
            { title: '操作', key: 'ops', width: 210, customRender: ({ record }) => actionButtons([
              { text: '编辑', show: this.can('user:edit'), run: () => this.openUser(record) },
              { text: '重置密码', show: this.can('user:edit'), run: () => this.resetPassword(record) },
              { text: '删除', danger: true, show: this.can('user:delete'), run: () => this.deleteUser(record) }
            ]) }
          ];
        },
        colRoles() {
          return [
            { title: '角色编码', dataIndex: 'roleCode', key: 'roleCode', width: 170, customRender: ({ text }) => mono(text) },
            { title: '角色名称', dataIndex: 'roleName', key: 'roleName', width: 150 },
            { title: '类型', key: 'roleType', width: 90, customRender: ({ record }) => this.roleTypeText(record.roleType) },
            { title: '用户数', dataIndex: 'userCount', key: 'userCount', width: 90 },
            { title: '权限数', dataIndex: 'permissionCount', key: 'permissionCount', width: 90 },
            { title: '数据范围', key: 'scopeType', width: 140, customRender: ({ record }) => tag('default', this.scopeText(record.scopeType)) },
            { title: '内置', key: 'isBuiltIn', width: 80, customRender: ({ record }) => (record.isBuiltIn ? '是' : '否') },
            { title: '操作', key: 'ops', width: 280, customRender: ({ record }) => actionButtons([
              { text: '分配权限', run: () => this.openRolePerms(record) },
              { text: '数据范围', run: () => this.openScope(record) },
              { text: '编辑', show: this.can('role:edit'), run: () => this.openRole(record) },
              { text: '删除', danger: true, show: this.can('role:delete') && !record.isBuiltIn, run: () => this.deleteRole(record) }
            ]) }
          ];
        },
        colPermissionItems() {
          return [
            { title: '权限码', dataIndex: 'permCode', key: 'permCode', customRender: ({ text }) => mono(text) },
            { title: '类型', key: 'permType', width: 110,
              customRender: ({ record }) => tag(record.permType === 'MENU' ? 'blue' : (record.permType === 'BUTTON' ? 'orange' : 'default'), record.permType) },
            { title: '资源路径', key: 'resourcePath', customRender: ({ record }) => smallMuted(record.resourcePath) },
            { title: '排序', dataIndex: 'sortNo', key: 'sortNo', width: 80 }
          ];
        },
        colOrgs() {
          return [
            { title: '组织编码', dataIndex: 'orgCode', key: 'orgCode', width: 160, customRender: ({ text }) => mono(text) },
            { title: '组织名称', key: 'orgName', width: 220,
              customRender: ({ record }) => h('span', [
                h('span', { class: 'indent', style: 'display:inline-block;width:' + (this.orgLevel(record) * 18) + 'px' }),
                h('span', record.orgName)
              ]) },
            { title: '类型', key: 'orgType', width: 100, customRender: ({ record }) => this.orgTypeText(record.orgType) },
            { title: '金蝶组织', key: 'kingdeeOrgId', width: 140, customRender: ({ record }) => mono(dash(record.kingdeeOrgId)) },
            { title: 'U9 组织', key: 'u9OrgId', width: 140, customRender: ({ record }) => mono(dash(record.u9OrgId)) },
            { title: '状态', key: 'status', width: 90,
              customRender: ({ record }) => tag(record.status === 'ACTIVE' ? 'success' : 'default', record.status) },
            { title: '操作', key: 'ops', width: 150, customRender: ({ record }) => actionButtons([
              { text: '编辑', show: this.can('org:edit'), run: () => this.openOrg(record) },
              { text: '删除', danger: true, show: this.can('org:edit'), run: () => this.deleteOrg(record) }
            ]) }
          ];
        },
        colAudit() {
          return [
            { title: '时间', key: 'createdAt', width: 175, customRender: ({ record }) => h('span', { class: 'small nowrap' }, this.fmt(record.createdAt)) },
            { title: '操作人', key: 'operator', width: 130, customRender: ({ record }) => dash(record.operatorName || record.operatorId) },
            { title: '模块', dataIndex: 'module', key: 'module', width: 120 },
            { title: '动作', key: 'action', width: 160, customRender: ({ record }) => chip(record.action) },
            { title: '对象', key: 'targetKey', width: 180, customRender: ({ record }) => dash(record.targetKey) },
            { title: '结果', key: 'result', width: 90,
              customRender: ({ record }) => tag(record.result === 'SUCCESS' ? 'success' : 'error', record.result === 'SUCCESS' ? '成功' : '失败') },
            { title: 'IP', key: 'operatorIp', width: 140, customRender: ({ record }) => smallMuted(record.operatorIp) },
            { title: 'TraceId', key: 'traceId', width: 200, customRender: ({ record }) => mono(record.traceId) }
          ];
        },
        colConnectors() {
          return [
            { title: '连接器', dataIndex: 'connectorName', key: 'connectorName', width: 180 },
            { title: '系统', key: 'systemType', width: 130,
              customRender: ({ record }) => tag(record.systemType === 'KINGDEE_CLOUD' ? 'blue' : 'orange', this.systemText(record.systemType)) },
            { title: '服务地址', key: 'endpoint', width: 260, customRender: ({ record }) => mono(record.endpoint) },
            { title: '账套', key: 'accountId', width: 130, customRender: ({ record }) => h('span', { class: 'small' }, dash(record.accountId)) },
            { title: '鉴权', key: 'authType', width: 130, customRender: ({ record }) => h('span', { class: 'small' }, dash(record.authType)) },
            { title: '任务数', dataIndex: 'taskCount', key: 'taskCount', width: 90 },
            { title: '最近测试', key: 'lastTestAt', width: 200, customRender: ({ record }) => h('span', { class: 'small muted' }, [
              this.fmt(record.lastTestAt),
              record.lastTestResult ? ' · ' + (record.lastTestResult.success ? '通过' : '失败') : ''
            ]) },
            { title: '状态', key: 'enabled', width: 90,
              customRender: ({ record }) => tag(record.enabled ? 'success' : 'default', record.enabled ? '启用' : '停用') },
            { title: '操作', key: 'ops', width: 230, customRender: ({ record }) => actionButtons([
              { text: '测试', run: () => this.testConnector(record) },
              { text: '编辑', show: this.can('connector:edit'), run: () => this.openConnector(record) },
              { text: record.enabled ? '停用' : '启用', show: this.can('connector:edit'), run: () => this.toggleConnector(record) },
              { text: '删除', danger: true, show: this.can('connector:edit'), run: () => this.deleteConnector(record) }
            ]) }
          ];
        },
        colMappings() {
          return [
            { title: '系统', key: 'sourceSystem', width: 130,
              customRender: ({ record }) => tag(record.sourceSystem === 'KINGDEE_CLOUD' ? 'blue' : 'orange', this.systemText(record.sourceSystem)) },
            { title: '业务对象', dataIndex: 'businessObject', key: 'businessObject', width: 150 },
            { title: '源字段', key: 'sourceField', width: 170, customRender: ({ record }) => mono(record.sourceField) },
            { title: '目标字段', key: 'targetField', width: 230, customRender: ({ record }) => mono(record.targetField) },
            { title: '规则', key: 'ruleCode', width: 120, customRender: ({ record }) => tag('default', dash(record.ruleCode)) },
            { title: '版本', key: 'version', width: 80, customRender: ({ record }) => 'v' + dash(record.version) },
            { title: '状态', key: 'enabled', width: 90,
              customRender: ({ record }) => tag(record.enabled ? 'success' : 'default', record.enabled ? '生效' : '停用') },
            { title: '更新时间', key: 'updatedAt', width: 170, customRender: ({ record }) => smallMuted(this.fmt(record.updatedAt)) },
            { title: '操作', key: 'ops', width: 110, customRender: ({ record }) => actionButtons([
              { text: record.enabled ? '停用' : '启用', show: this.can('mapping:edit'), run: () => this.toggleMapping(record) }
            ]) }
          ];
        },
        colMdmCodes() {
          return [
            { title: '对象', key: 'objectType', width: 120, customRender: ({ record }) => tag('blue', record.objectType) },
            { title: '标准编码', key: 'stdCode', width: 190, customRender: ({ record }) => h('span', [
              mono(record.stdCode),
              record.conflict ? tag('error', '冲突', 'margin-left:6px') : null
            ]) },
            { title: '标准名称', dataIndex: 'stdName', key: 'stdName', width: 180 },
            { title: '金蝶编码', key: 'kingdeeCode', width: 150, customRender: ({ record }) => mono(dash(record.kingdeeCode)) },
            { title: 'U9 编码', key: 'u9Code', width: 150, customRender: ({ record }) => mono(dash(record.u9Code)) },
            { title: '类型', dataIndex: 'mappingType', key: 'mappingType', width: 90 },
            { title: '有效期', key: 'valid', width: 200, customRender: ({ record }) => smallMuted(this.fmtDate(record.validFrom) + ' ~ ' + (record.validTo ? this.fmtDate(record.validTo) : '长期')) },
            { title: '状态', key: 'status', width: 90,
              customRender: ({ record }) => tag(record.status === 'ACTIVE' ? 'success' : 'default', record.status === 'ACTIVE' ? '生效' : '停用') },
            { title: '操作', key: 'ops', width: 150, customRender: ({ record }) => actionButtons([
              { text: '编辑', show: this.can('mdm:edit'), run: () => this.openMdmMapping(record) },
              { text: '删除', danger: true, show: this.can('mdm:edit'), run: () => this.deleteMdmMapping(record) }
            ]) }
          ];
        },
        colMaterials() {
          return [
            { title: '标准编码', key: 'stdCode', width: 180, customRender: ({ record }) => mono(record.stdCode) },
            { title: '名称', dataIndex: 'materialName', key: 'materialName' },
            { title: '规格', key: 'spec', width: 160, customRender: ({ record }) => dash(record.spec) },
            { title: '单位', key: 'unitCode', width: 90, customRender: ({ record }) => dash(record.unitCode) },
            { title: '物料组', key: 'materialGroup', width: 130, customRender: ({ record }) => dash(record.materialGroup) },
            { title: '税率', key: 'taxRate', width: 90, customRender: ({ record }) => dash(record.taxRate) },
            { title: '来源', key: 'orgName', width: 150, customRender: ({ record }) => tag('default', dash(record.orgName)) },
            { title: '状态', key: 'status', width: 90,
              customRender: ({ record }) => tag(record.status === 'ACTIVE' ? 'success' : 'default', record.status) }
          ];
        },
        colPartners() {
          return [
            { title: '标准编码', key: 'stdCode', width: 180, customRender: ({ record }) => mono(record.stdCode) },
            { title: '名称', dataIndex: 'partnerName', key: 'partnerName' },
            { title: '类型', key: 'objectType', width: 130, customRender: ({ record }) => tag('blue', record.objectType) },
            { title: '统一信用代码', key: 'creditCode', width: 200, customRender: ({ record }) => mono(dash(record.creditCode)) },
            { title: '金蝶编码', key: 'kingdeeCode', width: 150, customRender: ({ record }) => mono(dash(record.kingdeeCode)) },
            { title: 'U9 编码', key: 'u9Code', width: 150, customRender: ({ record }) => mono(dash(record.u9Code)) },
            { title: '更新时间', key: 'updatedAt', width: 170, customRender: ({ record }) => smallMuted(this.fmt(record.updatedAt)) },
            { title: '状态', key: 'status', width: 90,
              customRender: ({ record }) => tag(record.status === 'ACTIVE' ? 'success' : 'default', record.status) }
          ];
        },
        colEmployees() {
          return [
            { title: '工号', key: 'employeeNo', width: 160, customRender: ({ record }) => mono(record.employeeNo) },
            { title: '姓名', dataIndex: 'employeeName', key: 'employeeName', width: 160 },
            { title: '部门', key: 'deptCode', width: 160, customRender: ({ record }) => dash(record.deptCode) },
            { title: '组织', key: 'orgName', width: 180, customRender: ({ record }) => dash(record.orgName || record.orgId) },
            { title: '来源', key: 'sourceSystem', width: 150, customRender: ({ record }) => tag('default', record.sourceSystem) },
            { title: '状态', key: 'status', width: 100,
              customRender: ({ record }) => tag(record.status === 'ACTIVE' ? 'success' : 'default', record.status) }
          ];
        },
        colJobs() {
          return [
            { title: '任务', key: 'jobName', width: 220, customRender: ({ record }) => twoLine(record.jobName, record.jobCode) },
            { title: '数据源', key: 'connectorName', width: 160, customRender: ({ record }) => h('span', { class: 'small' }, dash(record.connectorName)) },
            { title: '对象', key: 'businessObject', width: 140, customRender: ({ record }) => tag('default', record.businessObject) },
            { title: '模式', dataIndex: 'syncMode', key: 'syncMode', width: 120 },
            { title: 'Cron', key: 'cronExpr', width: 150, customRender: ({ record }) => mono(dash(record.cronExpr)) },
            { title: '水位线', key: 'watermark', width: 175, customRender: ({ record }) => h('span', { class: 'small muted nowrap' }, this.fmt(record.watermark)) },
            { title: '最近批次', key: 'lastBatchNo', width: 200, customRender: ({ record }) => (record.lastBatchNo
              ? h('div', [tag(this.batchTag(record.lastBatchStatus), record.lastBatchStatus, 'margin:0 0 2px'), h('div', { class: 'mono small muted' }, record.lastBatchNo)])
              : h('span', { class: 'muted' }, '—')) },
            { title: '状态', key: 'enabled', width: 90,
              customRender: ({ record }) => tag(record.enabled ? 'success' : 'default', record.enabled ? '启用' : '停用') },
            { title: '操作', key: 'ops', width: 290, customRender: ({ record }) => actionButtons([
              { text: '执行', show: this.can('syncjob:run'), run: () => this.runJob(record) },
              { text: '终止', show: this.can('syncjob:run'), run: () => this.stopJob(record) },
              { text: '水位线', run: () => this.openWatermark(record) },
              { text: '编辑', show: this.can('syncjob:edit'), run: () => this.openJob(record) },
              { text: record.enabled ? '停用' : '启用', show: this.can('syncjob:edit'), run: () => this.toggleJob(record) }
            ]) }
          ];
        },
        colBatches() {
          return [
            { title: '批次号', key: 'batchNo', width: 190, customRender: ({ record }) => mono(record.batchNo) },
            { title: '任务', key: 'jobName', width: 210, customRender: ({ record }) => twoLine(record.jobName, record.jobCode) },
            { title: '触发', key: 'triggerType', width: 110, customRender: ({ record }) => tag('default', record.triggerType) },
            { title: '状态', key: 'status', width: 110, customRender: ({ record }) => tag(this.batchTag(record.status), record.status) },
            { title: '成功/失败', key: 'counts', width: 120, customRender: ({ record }) => h('span', [
              h('span', { style: 'color:var(--ok)' }, String(record.okCount ?? 0)),
              ' / ',
              h('span', { style: record.failCount ? 'color:var(--danger)' : '' }, String(record.failCount ?? 0))
            ]) },
            { title: '耗时', key: 'elapsedMs', width: 110, customRender: ({ record }) => h('span', { class: 'small' }, (record.elapsedMs ?? '—') + ' ms') },
            { title: '水位线区间', key: 'watermark', width: 330, customRender: ({ record }) => h('span', { class: 'small muted nowrap' }, this.fmt(record.watermarkStart) + ' → ' + this.fmt(record.watermarkEnd)) },
            { title: '开始时间', key: 'startedAt', width: 170, customRender: ({ record }) => smallMuted(this.fmt(record.startedAt)) },
            { title: '操作', key: 'ops', width: 100, customRender: ({ record }) => actionButtons([
              { text: '详情', run: () => this.openBatch(record.batchNo) }
            ]) }
          ];
        },
        colErrors() {
          return [
            { title: '批次', key: 'batchNo', width: 190, customRender: ({ record }) => mono(record.batchNo) },
            { title: '来源系统', key: 'sourceSystem', width: 130, customRender: ({ record }) => this.systemText(record.sourceSystem) },
            { title: '错误码', key: 'errorCode', width: 150, customRender: ({ record }) => tag('error', record.errorCode) },
            { title: '错误信息', key: 'errorMessage', width: 380, customRender: ({ record }) => h('div', { class: 'small', style: 'max-width:420px' }, dash(record.errorMessage)) },
            { title: '幂等键', key: 'idempotentKey', width: 180, customRender: ({ record }) => mono(dash(record.idempotentKey)) },
            { title: '重试', key: 'retried', width: 100, customRender: ({ record }) => tag(record.retried ? 'success' : 'warning', record.retried ? '已重试' : '待处理') },
            { title: '发生时间', key: 'createdAt', width: 170, customRender: ({ record }) => smallMuted(this.fmt(record.createdAt)) },
            { title: '操作', key: 'ops', width: 100, customRender: ({ record }) => actionButtons([
              { text: '重试', show: this.can('synclog:retry') && !record.retried, run: () => this.retryError(record) }
            ]) }
          ];
        },
        colOrders() {
          return [
            { title: '单据号', key: 'billNo', width: 180, customRender: ({ record }) => mono(record.billNo) },
            { title: '类型', key: 'billType', width: 140, customRender: ({ record }) => tag('blue', record.billType) },
            { title: '来源', key: 'sourceSystem', width: 130, customRender: ({ record }) => tag('default', this.systemText(record.sourceSystem)) },
            { title: '组织', key: 'orgName', width: 150, customRender: ({ record }) => dash(record.orgName) },
            { title: '往来单位', key: 'partnerStdCode', width: 170, customRender: ({ record }) => mono(dash(record.partnerStdCode)) },
            { title: '金额', key: 'amount', width: 150, customRender: ({ record }) => mono(dash(record.amount) + ' ' + (record.currency || '')) },
            { title: '期间', key: 'period', width: 110, customRender: ({ record }) => dash(record.period) },
            { title: '明细', dataIndex: 'itemCount', key: 'itemCount', width: 80 },
            { title: '更新时间', key: 'updatedAt', width: 170, customRender: ({ record }) => smallMuted(this.fmt(record.updatedAt)) },
            { title: '操作', key: 'ops', width: 90, customRender: ({ record }) => actionButtons([
              { text: '详情', run: () => this.openOrder(record.id) }
            ]) }
          ];
        },
        colReconcile() {
          return [
            { title: '组织', key: 'orgName', width: 150, customRender: ({ record }) => dash(record.orgName) },
            { title: '期间', dataIndex: 'period', key: 'period', width: 110 },
            { title: '订单号', key: 'sourceOrderNo', width: 190, customRender: ({ record }) => mono(record.sourceOrderNo) },
            { title: '状态', key: 'matchStatus', width: 140, customRender: ({ record }) => tag(this.reconcileTag(record.matchStatus), record.matchStatus) },
            { title: '业务单数', dataIndex: 'bizCount', key: 'bizCount', width: 100 },
            { title: '财务单数', dataIndex: 'finCount', key: 'finCount', width: 100 },
            { title: '业务金额', key: 'bizAmount', width: 140, customRender: ({ record }) => mono(record.bizAmount) },
            { title: '财务金额', key: 'finAmount', width: 140, customRender: ({ record }) => mono(record.finAmount) },
            { title: '差异', key: 'diffAmount', width: 130, customRender: ({ record }) => h('span', { class: 'mono', style: Number(record.diffAmount) ? 'color:var(--danger)' : '' }, dash(record.diffAmount)) },
            { title: '更新时间', key: 'updatedAt', width: 170, customRender: ({ record }) => smallMuted(this.fmt(record.updatedAt)) }
          ];
        },
        colApps() {
          return [
            { title: '应用', key: 'appName', width: 220, customRender: ({ record }) => twoLine(record.appName, record.credentialsRef) },
            { title: 'AppKey', key: 'appKey', width: 220, customRender: ({ record }) => mono(record.appKey) },
            { title: '权限', key: 'permCodes', width: 260, customRender: ({ record }) => (record.permCodes || []).map(p => tag('default', p, 'margin:0 4px 4px 0')) },
            { title: '组织范围', key: 'orgScope', width: 120, customRender: ({ record }) => tag('blue', record.orgScope) },
            { title: '订阅', dataIndex: 'subscriptionCount', key: 'subscriptionCount', width: 80 },
            { title: '最近调用', key: 'lastUsedAt', width: 170, customRender: ({ record }) => smallMuted(this.fmt(record.lastUsedAt)) },
            { title: '状态', key: 'status', width: 100, customRender: ({ record }) => tag(record.status === 'ACTIVE' ? 'success' : 'default', record.status) },
            { title: '操作', key: 'ops', width: 240, customRender: ({ record }) => actionButtons([
              { text: '订阅', run: () => this.openSubs(record) },
              { text: '日志', run: () => this.openLogs(record) },
              { text: '编辑', show: this.can('app:edit'), run: () => this.openApp(record) },
              { text: '删除', danger: true, show: this.can('app:edit'), run: () => this.deleteApp(record) }
            ]) }
          ];
        },
        colSubscriptions() {
          return [
            { title: '主题', key: 'topic', width: 170, customRender: ({ record }) => tag('blue', record.topic) },
            { title: '回调地址', key: 'callbackUrl', customRender: ({ record }) => mono(record.callbackUrl) },
            { title: '状态', key: 'enabled', width: 90, customRender: ({ record }) => tag(record.enabled ? 'success' : 'default', record.enabled ? '启用' : '停用') },
            { title: '更新时间', key: 'updatedAt', width: 170, customRender: ({ record }) => smallMuted(this.fmt(record.updatedAt)) },
            { title: '操作', key: 'ops', width: 130, customRender: ({ record }) => actionButtons([
              { text: record.enabled ? '停用' : '启用', run: () => this.toggleSubscription(record) },
              { text: '删除', danger: true, run: () => this.deleteSubscription(record) }
            ]) }
          ];
        },
        colAppLogs() {
          return [
            { title: '时间', key: 'createdAt', width: 170, customRender: ({ record }) => h('span', { class: 'small nowrap' }, this.fmt(record.createdAt)) },
            { title: '事件', dataIndex: 'eventType', key: 'eventType', width: 170 },
            { title: 'HTTP', key: 'httpStatus', width: 90, customRender: ({ record }) => dash(record.httpStatus) },
            { title: '结果', key: 'status', width: 100, customRender: ({ record }) => tag(record.status === 'SUCCESS' ? 'success' : 'error', record.status) },
            { title: '尝试', dataIndex: 'attempt', key: 'attempt', width: 80 },
            { title: '说明', key: 'responseExcerpt', customRender: ({ record }) => h('span', { class: 'small' }, dash(record.responseExcerpt)) }
          ];
        },
        colBatchErrorGroups() {
          return [
            { title: '错误码', key: 'errorCode', width: 160, customRender: ({ record }) => tag('error', record.errorCode) },
            { title: '数量', dataIndex: 'count', key: 'count', width: 90 },
            { title: '示例', key: 'sample', customRender: ({ record }) => h('span', { class: 'small' }, dash(record.sample)) }
          ];
        },
        colOrderItems() {
          return [
            { title: '行号', dataIndex: 'lineNo', key: 'lineNo', width: 80 },
            { title: '物料', key: 'materialStdCode', width: 180, customRender: ({ record }) => mono(dash(record.materialStdCode)) },
            { title: '数量', dataIndex: 'qty', key: 'qty', width: 100 },
            { title: '单位', key: 'unitCode', width: 90, customRender: ({ record }) => dash(record.unitCode) },
            { title: '单价', key: 'price', width: 120, customRender: ({ record }) => mono(dash(record.price)) },
            { title: '金额', key: 'amount', width: 130, customRender: ({ record }) => mono(record.amount) },
            { title: '税额', key: 'taxAmount', width: 130, customRender: ({ record }) => mono(dash(record.taxAmount)) }
          ];
        },
      },

      mounted() {
        this.onViewportResize = () => { this.viewportH = window.innerHeight; };
        this.onHotkey = (e) => {
          if ((e.metaKey || e.ctrlKey) && (e.key === 'k' || e.key === 'K')) {
            e.preventDefault();
            this.focusNavSearch();
          }
        };
        window.addEventListener('resize', this.onViewportResize);
        window.addEventListener('keydown', this.onHotkey);
        if (this.token) {
          this.restoreSession();
        } else {
          this.loadCaptcha();
        }
      },
      beforeUnmount() {
        if (this.onViewportResize) window.removeEventListener('resize', this.onViewportResize);
        if (this.onHotkey) window.removeEventListener('keydown', this.onHotkey);
      },

      methods: {
        /* ---------------- 基础 ---------------- */
        async api(path, options) {
          const opt = options || {};
          const headers = { Authorization: 'Bearer ' + this.token };
          if (opt.body !== undefined) headers['Content-Type'] = 'application/json';
          const query = opt.query ? this.buildQuery(opt.query) : '';
          let res;
          try {
            res = await fetch(API_BASE + path + query, {
              method: opt.method || 'GET',
              headers,
              body: opt.body !== undefined ? JSON.stringify(opt.body) : undefined
            });
          } catch (e) {
            throw new Error('网络异常：' + e.message);
          }
          const text = await res.text();
          let json;
          try { json = text ? JSON.parse(text) : {}; } catch (e) { throw new Error('返回数据解析失败'); }
          if (res.status === 401) {
            if (opt.allowUnauthorized) throw new Error(json.message || '账号或密码错误');
            this.clearSession();
            throw new Error(json.message && json.message !== '未登录' ? json.message : '登录已过期，请重新登录');
          }
          if (json.code !== undefined && json.code !== 0) throw new Error(json.message || '请求失败');
          if (!res.ok) throw new Error(json.message || ('HTTP ' + res.status));
          return json.data;
        },

        buildQuery(params) {
          const parts = [];
          Object.keys(params || {}).forEach(k => {
            const v = params[k];
            if (v === undefined || v === null || v === '') return;
            parts.push(encodeURIComponent(k) + '=' + encodeURIComponent(v));
          });
          return parts.length ? ('?' + parts.join('&')) : '';
        },

        toast(text, type) {
          const msg = text || '操作完成';
          if (type === 'err') A.message.error(msg);
          else if (type === 'ok') A.message.success(msg);
          else A.message.info(msg);
        },

        confirmDelete(content, action) {
          A.Modal.confirm({
            title: '删除确认',
            content,
            okText: '删除',
            okType: 'danger',
            cancelText: '取消',
            onOk: async () => {
              try {
                await action();
              } catch (e) {
                this.toast(e.message || '操作失败', 'err');
                throw e;
              }
            }
          });
        },

        pager(p, loader) {
          return {
            current: p.pageIndex || 1,
            pageSize: p.pageSize || 20,
            total: p.total || 0,
            showSizeChanger: false,
            showQuickJumper: true,
            locale: { jump_to: '跳至', page: '页', items_per_page: '条/页' },
            showTotal: t => '共 ' + t + ' 条',
            onChange: page => loader(page)
          };
        },

        can(code) {
          return (this.perms || []).indexOf(code) >= 0;
        },

        go(page) {
          this.page = page;
          this.addTab(page);
          const loaders = {
            users: () => this.loadUsers(1), roles: () => this.loadRoles(1),
            permissions: () => this.loadPermissions(), orgs: () => this.loadOrgs(),
            audit: () => this.loadAudit(1), connectors: () => this.loadConnectors(1),
            mappings: () => this.loadMappings(1), mdmCodes: () => this.loadMdmMappings(1),
            mdmMaster: () => this.loadMdmSummary(),
            syncJobs: () => this.loadJobs(), batches: () => this.loadBatches(1),
            errors: () => this.loadErrors(1), orders: () => this.loadOrders(1),
            reconcile: () => this.loadReconcile(1), apps: () => this.loadApps(1),
            profile: () => this.loadProfile()
          };
          if (loaders[page]) loaders[page]();
        },

        /* ---------- 侧栏：图标导航 + 顶栏搜索 ---------- */
        navCount(key) {
          if (key === 'errors') return this.errors.total || 0;
          if (key === 'reconcile') {
            return (this.reconcileStats.AMOUNT_DIFF || 0) + (this.reconcileStats.MISSING_FIN || 0)
              + (this.reconcileStats.MISSING_BIZ || 0);
          }
          return 0;
        },
        focusNavSearch() {
          const el = document.getElementById('nav-search');
          if (el) { el.focus(); el.select(); }
        },
        onNavSearch() {
          const kw = (this.navSearch || '').trim().toLowerCase();
          if (!kw) return;
          const items = this.visibleNavGroups.reduce((acc, g) => acc.concat(g.items), []);
          const hit = items.find(i => i.label.toLowerCase().includes(kw) || i.key.toLowerCase().includes(kw));
          if (!hit) { this.toast('未找到匹配的菜单', 'err'); return; }
          this.go(hit.key);
          this.navSearch = '';
        },

        /* ---------- 页签（面包屑 / Tab 两种模式） ---------- */
        addTab(page) {
          if (!TITLES[page]) return;
          if (!this.openedTabs.some(t => t.key === page)) {
            this.openedTabs.push({ key: page, title: TITLES[page] });
            this.persistTabs();
          }
        },

        persistTabs() {
          try { localStorage.setItem('datahub.tabs', JSON.stringify(this.openedTabs)); } catch (e) { /* 忽略 */ }
        },

        onNavModeChange(e) {
          this.navMode = e && e.target ? e.target.value : e;
          localStorage.setItem('datahub.navMode', this.navMode);
          if (this.navMode === 'tabs') this.addTab(this.page);
        },

        onTabEdit(key, action) {
          if (action === 'remove') this.removeTab(key);
        },

        removeTab(key) {
          const idx = this.openedTabs.findIndex(t => t.key === key);
          if (idx < 0) return;
          const wasActive = this.page === key;
          this.openedTabs.splice(idx, 1);
          if (!this.openedTabs.length) {
            this.openedTabs = [{ key: 'profile', title: TITLES.profile }];
          }
          this.persistTabs();
          if (wasActive) {
            const next = this.openedTabs[Math.min(idx, this.openedTabs.length - 1)];
            this.go(next ? next.key : this.firstPage());
          }
        },

        closeAllTabs() {
          this.openedTabs = [];
          this.go(this.firstPage());
          this.toast('已关闭所有页签');
        },

        closeOtherTabs() {
          this.openedTabs = this.openedTabs.filter(t => t.key === this.page);
          if (!this.openedTabs.length) this.addTab(this.page);
          this.persistTabs();
          this.toast('已关闭其他页签');
        },

        closeLeftTabs() {
          const idx = this.openedTabs.findIndex(t => t.key === this.page);
          if (idx <= 0) { this.toast('左侧没有可关闭的页签'); return; }
          this.openedTabs = this.openedTabs.slice(idx);
          this.persistTabs();
          this.toast('已关闭左侧页签');
        },

        closeRightTabs() {
          const idx = this.openedTabs.findIndex(t => t.key === this.page);
          if (idx < 0 || idx >= this.openedTabs.length - 1) { this.toast('右侧没有可关闭的页签'); return; }
          this.openedTabs = this.openedTabs.slice(0, idx + 1);
          this.persistTabs();
          this.toast('已关闭右侧页签');
        },

        onTabsMenu(info) {
          const map = { all: this.closeAllTabs, others: this.closeOtherTabs, left: this.closeLeftTabs, right: this.closeRightTabs };
          if (map[info.key]) map[info.key]();
        },

        /* ---------- 标签页右键菜单 ---------- */
        onTabContextMenu(e) {
          const el = e.target.closest('.ant-tabs-tab');
          if (!el) return;
          let key = el.getAttribute('data-node-key');
          if (!key) {
            const idx = Array.from(el.parentNode.children).indexOf(el);
            key = (this.openedTabs[idx] || {}).key || '';
          }
          if (key && key !== this.page) this.go(key);
          this.tabCtx = { visible: true, x: e.clientX, y: e.clientY, key };
        },

        ctxTabAction(action) {
          this.tabCtx.visible = false;
          const map = { all: this.closeAllTabs, others: this.closeOtherTabs, left: this.closeLeftTabs, right: this.closeRightTabs };
          if (map[action]) map[action]();
        },

        onUserMenu(info) {
          if (info.key === 'logout') this.logout();
          else this.go(info.key);
        },

        maxPage(p) { return Math.max(1, Math.ceil((p.total || 0) / (p.pageSize || 20))); },

        fmt(v) {
          if (!v) return '—';
          const d = new Date(v);
          if (isNaN(d.getTime())) return String(v);
          const p = n => String(n).padStart(2, '0');
          return d.getFullYear() + '-' + p(d.getMonth() + 1) + '-' + p(d.getDate()) + ' ' +
            p(d.getHours()) + ':' + p(d.getMinutes()) + ':' + p(d.getSeconds());
        },
        fmtDate(v) {
          if (!v) return '—';
          const d = new Date(v);
          if (isNaN(d.getTime())) return String(v);
          const p = n => String(n).padStart(2, '0');
          return d.getFullYear() + '-' + p(d.getMonth() + 1) + '-' + p(d.getDate());
        },

        systemText(t) {
          return { KINGDEE_CLOUD: '金蝶云星空', U9_CLOUD: '用友 U9' }[t] || t || '—';
        },
        roleTypeText(t) {
          return { ADMIN: '管理', BUSINESS: '业务', AUDIT: '审计', SERVICE: '服务' }[t] || t || '—';
        },
        scopeText(s) {
          return { ALL: '全部数据', SELF: '本组织', SELF_AND_CHILD: '本组织及下级', CUSTOM: '自定义' }[s] || s || '—';
        },
        orgTypeText(t) {
          return { GROUP: '集团', LEGAL: '法人', FACTORY: '工厂', DEPT: '部门', COMPANY: '公司' }[t] || t || '—';
        },
        moduleText(m) {
          return { menu: '菜单权限', user: '用户', role: '角色', permission: '权限', org: '组织',
            auditlog: '审计', connector: '数据源', mapping: '字段映射', mdm: '主数据', syncjob: '同步任务',
            synclog: '批次日志', standarddata: '标准数据', reconcile: '对账', app: '应用' }[m] || m;
        },
        batchTag(s) {
          return { SUCCESS: 'success', PARTIAL: 'warning', FAILED: 'error', RUNNING: 'processing', STOPPED: 'default' }[s] || 'default';
        },
        reconcileTag(s) {
          return { MATCHED: 'success', AMOUNT_DIFF: 'warning', MISSING_FIN: 'error', MISSING_BIZ: 'error' }[s] || 'default';
        },
        orgLevel(o) {
          let level = 0, cur = o, all = this.orgsFlat;
          while (cur && cur.parentId) { level++; cur = all.find(x => x.id === cur.parentId); if (level > 10) break; }
          return level;
        },

        /* ---------------- 登录 ---------------- */
        async loadCaptcha() {
          try {
            const data = await this.api('/auth/captcha');
            this.captcha = { enabled: data.enabled !== false, image: data.image, id: data.captchaId };
            this.loginForm.captcha = '';
          } catch (e) { /* 登录页接口异常时提示 */ this.loginError = e.message; }
        },

        async doLogin() {
          this.loginError = '';
          if (!this.loginForm.userName || !this.loginForm.password) {
            this.loginError = '请输入账号与密码'; return;
          }
          this.logging = true;
          try {
            const data = await this.api('/auth/login', {
              method: 'POST',
              allowUnauthorized: true,
              body: {
                userName: this.loginForm.userName,
                password: this.loginForm.password,
                captchaId: this.captcha.id,
                captcha: this.loginForm.captcha
              }
            });
            this.token = data.accessToken;
            this.refreshToken = data.refreshToken;
            this.user = data.user;
            this.perms = data.permissions || [];
            localStorage.setItem(TOKEN_KEY, this.token);
            localStorage.setItem(REFRESH_KEY, this.refreshToken);
            localStorage.setItem(USER_KEY, JSON.stringify(this.user));
            this.toast('登录成功，欢迎 ' + (this.user.displayName || this.user.userName), 'ok');
            this.go(this.firstPage());
          } catch (e) {
            this.loginError = e.message;
            if (this.captcha.enabled) this.loadCaptcha();
          } finally {
            this.logging = false;
          }
        },

        firstPage() {
          for (const g of NAV_GROUPS) {
            for (const i of g.items) if (!i.perm || this.can(i.perm)) return i.key;
          }
          return 'profile';
        },

        async restoreSession() {
          try {
            const me = await this.api('/auth/me');
            this.user = { id: me.id, userName: me.userName, displayName: me.displayName, orgName: me.orgName };
            this.perms = me.permissions || [];
            const allow = {};
            NAV_GROUPS.forEach(g => g.items.forEach(i => { allow[i.key] = !i.perm || this.can(i.perm); }));
            allow.profile = true;
            try {
              const saved = JSON.parse(localStorage.getItem('datahub.tabs') || '[]');
              this.openedTabs = (Array.isArray(saved) ? saved : []).filter(t => t && TITLES[t.key] && allow[t.key]);
            } catch (e) { this.openedTabs = []; }
            this.go(this.firstPage());
          } catch (e) {
            this.loadCaptcha();
          }
        },

        async logout() {
          try { await this.api('/auth/logout', { method: 'POST', body: { refreshToken: this.refreshToken } }); } catch (e) { /* 忽略 */ }
          this.clearSession();
          this.loadCaptcha();
          this.toast('已退出登录');
        },

        clearSession() {
          this.token = ''; this.refreshToken = ''; this.user = {}; this.perms = [];
          localStorage.removeItem(TOKEN_KEY);
          localStorage.removeItem(REFRESH_KEY);
          localStorage.removeItem(USER_KEY);
        },

        /* ---------------- 用户 ---------------- */
        async loadUsers(pageIndex) {
          const f = this.filters.users;
          const data = await this.api('/users', { query: {
            keyword: f.keyword, status: f.status, pageIndex: pageIndex || 1, pageSize: 20 } })
            .catch(e => { this.toast(e.message, 'err'); return null; });
          if (data) this.users = { items: data.items, total: data.total, pageIndex: data.pageIndex, pageSize: data.pageSize };
        },

        async ensureOrgOptions() {
          if (this.orgsFlat.length) return;
          const data = await this.api('/orgs').catch(() => null);
          if (data) this.orgsFlat = data.flat || [];
        },

        async openUser(u) {
          await this.ensureOrgOptions();
          const roleList = this.roles.items.length ? this.roles.items
            : (await this.api('/roles', { query: { pageSize: 200 } }).catch(() => ({ items: [] }))).items;
          const model = u ? {
            id: u.id, userName: u.userName, displayName: u.displayName, password: '', email: u.email,
            phone: u.phone, orgId: u.orgId, roleIds: (u.roles || []).map(r => r.id), status: u.status
          } : { id: null, userName: '', displayName: '', password: '', email: '', phone: '', orgId: null, roleIds: [], status: 'ACTIVE' };
          this.modal = {
            title: u ? '编辑用户' : '新增用户',
            model,
            fields: [
              { key: 'userName', label: '账号', type: 'text', required: true, disabled: !!u, placeholder: '4-32 位字母、数字、下划线或点' },
              { key: 'displayName', label: '姓名', type: 'text', required: true },
              { key: 'password', label: u ? '重置密码（留空不修改）' : '初始密码', type: 'password', placeholder: '8-32 位，含大小写与数字' },
              { key: 'email', label: '邮箱', type: 'text' },
              { key: 'phone', label: '手机', type: 'text' },
              { key: 'orgId', label: '所属组织', type: 'select', required: true,
                options: this.orgsFlat.map(o => ({ value: o.id, label: o.orgName })) },
              { key: 'roleIds', label: '角色', type: 'multiselect',
                options: roleList.map(r => ({ value: r.id, label: r.roleName })) },
              { key: 'status', label: '状态', type: 'select', options: [
                { value: 'ACTIVE', label: '启用' }, { value: 'DISABLED', label: '停用' }] }
            ],
            onSave: async () => {
              const body = {
                userName: model.userName, displayName: model.displayName, email: model.email,
                phone: model.phone, orgId: model.orgId, roleIds: model.roleIds, status: model.status
              };
              if (model.password) body.password = model.password;
              if (model.id) await this.api('/users/' + model.id, { method: 'PUT', body });
              else {
                if (!model.password) throw new Error('请填写初始密码');
                await this.api('/users', { method: 'POST', body });
              }
              this.toast('保存成功', 'ok');
              this.loadUsers(this.users.pageIndex);
            }
          };
        },

        async resetPassword(u) {
          this.modal = {
            title: '重置密码 · ' + u.userName,
            model: { password: '' },
            fields: [{ key: 'password', label: '新密码', type: 'password', required: true, hint: '8-32 位，含大小写与数字' }],
            onSave: async () => {
              await this.api('/users/' + u.id + '/reset-password', { method: 'POST', body: { password: this.modal.model.password } });
              this.toast('密码已重置', 'ok');
            }
          };
        },

        async deleteUser(u) {
          this.confirmDelete('确认删除用户 ' + u.userName + ' ？', async () => {
            await this.api('/users/' + u.id, { method: 'DELETE' });
            this.toast('已删除', 'ok');
            this.loadUsers(this.users.pageIndex);
          });
        },

        /* ---------------- 角色 ---------------- */
        async loadRoles(pageIndex) {
          const data = await this.api('/roles', { query: {
            keyword: this.filters.roles.keyword, pageIndex: pageIndex || 1, pageSize: 200 } })
            .catch(e => { this.toast(e.message, 'err'); return null; });
          if (data) this.roles = { items: data.items, total: data.total, pageIndex: data.pageIndex, pageSize: data.pageSize };
        },

        openRole(r) {
          const model = r ? { id: r.id, roleCode: r.roleCode, roleName: r.roleName, roleType: r.roleType, remark: r.remark }
            : { id: null, roleCode: '', roleName: '', roleType: 'BUSINESS', remark: '' };
          this.modal = {
            title: r ? '编辑角色' : '新增角色', model,
            fields: [
              { key: 'roleCode', label: '角色编码', type: 'text', required: true, disabled: !!(r && r.isBuiltIn), placeholder: '小写字母开头，如 data_admin' },
              { key: 'roleName', label: '角色名称', type: 'text', required: true },
              { key: 'roleType', label: '角色类型', type: 'select', options: [
                { value: 'ADMIN', label: '管理' }, { value: 'BUSINESS', label: '业务' },
                { value: 'AUDIT', label: '审计' }, { value: 'SERVICE', label: '服务' }] },
              { key: 'remark', label: '备注', type: 'textarea' }
            ],
            onSave: async () => {
              const body = { roleCode: model.roleCode, roleName: model.roleName, roleType: model.roleType, remark: model.remark };
              if (model.id) await this.api('/roles/' + model.id, { method: 'PUT', body });
              else await this.api('/roles', { method: 'POST', body });
              this.toast('保存成功', 'ok');
              this.loadRoles(1);
            }
          };
        },

        async openRolePerms(r) {
          if (!this.permissions.modules.length) await this.loadPermissions();
          const data = await this.api('/roles/' + r.id + '/permissions').catch(() => ({ permissionIds: [] }));
          this.permModal = { role: r, codes: (data.permissionIds || []).slice() };
        },

        allPermIds() {
          return (this.permissions.items || []).map(p => p.id);
        },

        onPermCheck(keys) {
          if (!this.permModal) return;
          this.permModal.codes = (Array.isArray(keys) ? keys : (keys && keys.checked) || []).slice();
        },

        async saveRolePerms() {
          try {
            await this.api('/roles/' + this.permModal.role.id + '/permissions', {
              method: 'PUT', body: { permissionIds: this.permModal.codes } });
            this.toast('权限已保存', 'ok');
            this.permModal = null;
            this.loadRoles(1);
          } catch (e) { this.toast(e.message, 'err'); }
        },

        async openScope(r) {
          await this.ensureOrgOptions();
          const data = await this.api('/roles/' + r.id + '/data-scope').catch(() => ({ scopeType: 'SELF', orgIds: [] }));
          this.scopeModal = { role: r, scopeType: data.scopeType || 'SELF', orgIds: (data.orgIds || []).slice() };
        },

        async saveScope() {
          try {
            await this.api('/roles/' + this.scopeModal.role.id + '/data-scope', {
              method: 'PUT',
              body: { scopeType: this.scopeModal.scopeType, orgIds: this.scopeModal.scopeType === 'CUSTOM' ? this.scopeModal.orgIds : [], factoryIds: [] }
            });
            this.toast('数据范围已保存', 'ok');
            this.scopeModal = null;
            this.loadRoles(1);
          } catch (e) { this.toast(e.message, 'err'); }
        },

        async deleteRole(r) {
          this.confirmDelete('确认删除角色 ' + r.roleName + ' ？', async () => {
            await this.api('/roles/' + r.id, { method: 'DELETE' });
            this.toast('已删除', 'ok');
            this.loadRoles(1);
          });
        },

        /* ---------------- 权限 ---------------- */
        async loadPermissions() {
          const data = await this.api('/permissions').catch(e => { this.toast(e.message, 'err'); return null; });
          if (data) this.permissions = { modules: data.modules || [], items: data.items || [] };
        },

        /* ---------------- 组织 ---------------- */
        async loadOrgs() {
          const data = await this.api('/orgs').catch(e => { this.toast(e.message, 'err'); return null; });
          if (data) this.orgsFlat = data.flat || [];
        },

        openOrg(o) {
          const model = o ? {
            id: o.id, orgCode: o.orgCode, orgName: o.orgName, orgType: o.orgType, parentId: o.parentId,
            kingdeeOrgId: o.kingdeeOrgId, u9OrgId: o.u9OrgId, status: o.status
          } : { id: null, orgCode: '', orgName: '', orgType: 'FACTORY', parentId: null, kingdeeOrgId: '', u9OrgId: '', status: 'ACTIVE' };
          this.modal = {
            title: o ? '编辑组织' : '新增组织', model,
            fields: [
              { key: 'orgCode', label: '组织编码', type: 'text', required: true },
              { key: 'orgName', label: '组织名称', type: 'text', required: true },
              { key: 'orgType', label: '组织类型', type: 'select', options: [
                { value: 'GROUP', label: '集团' }, { value: 'LEGAL', label: '法人' }, { value: 'FACTORY', label: '工厂' },
                { value: 'DEPT', label: '部门' }, { value: 'COMPANY', label: '公司' }] },
              { key: 'parentId', label: '上级组织', type: 'select',
                options: [{ value: null, label: '（无）' }].concat(this.orgsFlat.filter(x => !o || x.id !== o.id).map(x => ({ value: x.id, label: x.orgName }))) },
              { key: 'kingdeeOrgId', label: '金蝶组织编码', type: 'text' },
              { key: 'u9OrgId', label: 'U9 组织编码', type: 'text' },
              { key: 'status', label: '状态', type: 'select', options: [
                { value: 'ACTIVE', label: '启用' }, { value: 'DISABLED', label: '停用' }] }
            ],
            onSave: async () => {
              const body = { orgCode: model.orgCode, orgName: model.orgName, orgType: model.orgType,
                parentId: model.parentId, kingdeeOrgId: model.kingdeeOrgId, u9OrgId: model.u9OrgId, status: model.status };
              if (model.id) await this.api('/orgs/' + model.id, { method: 'PUT', body });
              else await this.api('/orgs', { method: 'POST', body });
              this.toast('保存成功', 'ok');
              this.loadOrgs();
            }
          };
        },

        async deleteOrg(o) {
          this.confirmDelete('确认删除组织 ' + o.orgName + ' ？', async () => {
            await this.api('/orgs/' + o.id, { method: 'DELETE' });
            this.toast('已删除', 'ok');
            this.loadOrgs();
          });
        },

        /* ---------------- 审计 ---------------- */
        async loadAudit(pageIndex) {
          const f = this.filters.audit;
          const data = await this.api('/audit-logs', { query: {
            module: f.module, action: f.action, result: f.result, pageIndex: pageIndex || 1, pageSize: 20 } })
            .catch(e => { this.toast(e.message, 'err'); return null; });
          if (data) this.audit = { items: data.items, total: data.total, pageIndex: data.pageIndex, pageSize: data.pageSize };
        },

        /* ---------------- 数据源 ---------------- */
        async loadConnectors(pageIndex) {
          const f = this.filters.connectors;
          const data = await this.api('/connectors', { query: {
            systemType: f.systemType, keyword: f.keyword, pageIndex: pageIndex || 1, pageSize: 20 } })
            .catch(e => { this.toast(e.message, 'err'); return null; });
          if (data) this.connectors = { items: data.items, total: data.total, pageIndex: data.pageIndex, pageSize: data.pageSize };
        },

        async openConnector(c) {
          await this.ensureOrgOptions();
          const model = c ? {
            id: c.id, systemType: c.systemType, connectorName: c.connectorName, endpoint: c.endpoint,
            accountId: c.accountId, authType: c.authType, credentialsRef: c.credentialsRef,
            pageSize: c.pageSize, orgId: c.orgId, enabled: c.enabled
          } : { id: null, systemType: 'U9_CLOUD', connectorName: '', endpoint: '', accountId: '',
            authType: 'APPSECRET', credentialsRef: '', pageSize: 500, orgId: null, enabled: true };
          this.modal = {
            title: c ? '编辑数据源' : '新增数据源', model,
            fields: [
              { key: 'systemType', label: '系统类型', type: 'select', options: [
                { value: 'KINGDEE_CLOUD', label: '金蝶云星空' }, { value: 'U9_CLOUD', label: '用友 U9' }] },
              { key: 'connectorName', label: '连接器名称', type: 'text', required: true },
              { key: 'endpoint', label: '服务地址', type: 'text', required: true, placeholder: 'https://... 或本地演示 http://localhost:5080/mock-erp/kingdee' },
              { key: 'accountId', label: '账套 / 租户', type: 'text', required: true },
              { key: 'authType', label: '鉴权方式', type: 'select', options: [
                { value: 'APPSECRET', label: 'AppKey/Secret' }, { value: 'OAUTH', label: 'OAuth' }] },
              { key: 'credentialsRef', label: '凭证引用', type: 'text', required: true, placeholder: 'ENV:KD_APP_SECRET' },
              { key: 'pageSize', label: '分页大小', type: 'number' },
              { key: 'orgId', label: '归属组织', type: 'select',
                options: [{ value: null, label: '（不限）' }].concat(this.orgsFlat.map(o => ({ value: o.id, label: o.orgName }))) },
              { key: 'enabled', label: '启用状态', type: 'switch', hint: '启用后允许任务调度' }
            ],
            onSave: async () => {
              const body = { systemType: model.systemType, connectorName: model.connectorName, endpoint: model.endpoint,
                accountId: model.accountId, authType: model.authType, credentialsRef: model.credentialsRef,
                pageSize: Number(model.pageSize) || 500, orgId: model.orgId, enabled: !!model.enabled };
              if (model.id) await this.api('/connectors/' + model.id, { method: 'PUT', body });
              else await this.api('/connectors', { method: 'POST', body });
              this.toast('保存成功', 'ok');
              this.loadConnectors(this.connectors.pageIndex);
            }
          };
        },

        async testConnector(c) {
          try {
            const data = await this.api('/connectors/' + c.id + '/test', { method: 'POST' });
            this.toast('连通性测试：' + (data.success === false ? '失败 ' + (data.message || '') : '通过'), data.success === false ? 'err' : 'ok');
            this.loadConnectors(this.connectors.pageIndex);
          } catch (e) { this.toast(e.message, 'err'); }
        },

        async toggleConnector(c) {
          try {
            await this.api('/connectors/' + c.id + '/status', { method: 'PUT', body: { enabled: !c.enabled } });
            this.toast('状态已更新', 'ok');
            this.loadConnectors(this.connectors.pageIndex);
          } catch (e) { this.toast(e.message, 'err'); }
        },

        async deleteConnector(c) {
          this.confirmDelete('确认删除数据源 ' + c.connectorName + ' ？', async () => {
            await this.api('/connectors/' + c.id, { method: 'DELETE' });
            this.toast('已删除', 'ok');
            this.loadConnectors(this.connectors.pageIndex);
          });
        },

        /* ---------------- 字段映射 ---------------- */
        async loadMappings(pageIndex) {
          const f = this.filters.mappings;
          const data = await this.api('/field-mappings', { query: {
            sourceSystem: f.sourceSystem, businessObject: f.businessObject, keyword: f.keyword,
            pageIndex: pageIndex || 1, pageSize: 20 } })
            .catch(e => { this.toast(e.message, 'err'); return null; });
          if (data) {
            this.mappings = { items: data.items, total: data.total, pageIndex: data.pageIndex, pageSize: data.pageSize };
            this.mappingMeta = { businessObjects: data.businessObjects || [], versions: data.versions || [] };
          }
        },

        openMapping() {
          const model = { sourceSystem: 'U9_CLOUD', businessObject: 'SALES_ORDER', sourceField: '',
            targetField: 'dwd_standard_order.', rule: 'DIRECT', ruleExtra: '', enabled: true };
          this.modal = {
            title: '新增字段映射', model,
            fields: [
              { key: 'sourceSystem', label: '来源系统', type: 'select', options: [
                { value: 'KINGDEE_CLOUD', label: '金蝶云星空' }, { value: 'U9_CLOUD', label: '用友 U9' }] },
              { key: 'businessObject', label: '业务对象', type: 'select',
                options: BUSINESS_OBJECTS.map(b => ({ value: b, label: b })) },
              { key: 'sourceField', label: '源字段', type: 'text', required: true },
              { key: 'targetField', label: '目标字段', type: 'text', required: true, placeholder: 'table.field，如 dwd_standard_order.amount' },
              { key: 'rule', label: '转换规则', type: 'select', options: ['DIRECT', 'DICT', 'MDM_CODE', 'ORG_MAP', 'DATE', 'AMOUNT4', 'CONCAT', 'DEFAULT']
                .map(r => ({ value: r, label: r })) },
              { key: 'ruleExtra', label: '规则参数（JSON，可空）', type: 'textarea', placeholder: '{"dict":{"A":"ACTIVE"}}' }
            ],
            onSave: async () => {
              let rule;
              try {
                rule = Object.assign({ rule: model.rule }, model.ruleExtra ? JSON.parse(model.ruleExtra) : {});
              } catch (e) { throw new Error('规则参数不是合法 JSON'); }
              await this.api('/field-mappings', { method: 'POST', body: {
                sourceSystem: model.sourceSystem, businessObject: model.businessObject,
                sourceField: model.sourceField, targetField: model.targetField,
                transformRule: rule, enabled: model.enabled } });
              this.toast('已生成新版本映射', 'ok');
              this.loadMappings(1);
            }
          };
        },

        async toggleMapping(m) {
          try {
            await this.api('/field-mappings/' + m.id + '/toggle', { method: 'PUT', body: { enabled: !m.enabled } });
            this.toast('状态已更新', 'ok');
            this.loadMappings(this.mappings.pageIndex);
          } catch (e) { this.toast(e.message, 'err'); }
        },

        openPreview() {
          this.previewModal = {
            sourceSystem: 'U9_CLOUD', businessObject: 'SALES_ORDER',
            payload: '{\n  "data": {\n    "billNo": "SO-DEMO-001",\n    "salesOrgCode": "u9-1001",\n    "customerCode": "U9-CUST-0321",\n    "currencyCode": "CNY",\n    "totalAmount": 1200,\n    "modifiedTime": "2026-12-22T10:00:00Z"\n  }\n}',
            result: ''
          };
        },

        async runPreview() {
          try {
            const payload = JSON.parse(this.previewModal.payload);
            const data = await this.api('/field-mappings/preview', { method: 'POST', body: {
              sourceSystem: this.previewModal.sourceSystem,
              businessObject: this.previewModal.businessObject,
              payload } });
            this.previewModal.result = JSON.stringify(data, null, 2);
          } catch (e) { this.toast(e.message, 'err'); }
        },

        /* ---------------- 编码映射 ---------------- */
        async loadMdmMappings(pageIndex) {
          const f = this.filters.mdm;
          const data = await this.api('/mdm/mappings', { query: {
            objectType: f.objectType, keyword: f.keyword, conflictOnly: f.conflictOnly ? true : '',
            pageIndex: pageIndex || 1, pageSize: 20 } })
            .catch(e => { this.toast(e.message, 'err'); return null; });
          if (data) {
            this.mdmMappings = { items: data.items, total: data.total, pageIndex: data.pageIndex, pageSize: data.pageSize };
            this.mdmMeta = { objectTypes: data.objectTypes || OBJECT_TYPES, conflictCount: data.conflictCount || 0 };
          }
        },

        openMdmMapping(m) {
          const model = m ? {
            id: m.id, objectType: m.objectType, stdCode: m.stdCode, stdName: m.stdName,
            kingdeeCode: m.kingdeeCode, u9Code: m.u9Code, mappingType: m.mappingType,
            validFrom: m.validFrom ? String(m.validFrom).slice(0, 10) : '',
            validTo: m.validTo ? String(m.validTo).slice(0, 10) : '', status: m.status
          } : { id: null, objectType: 'MATERIAL', stdCode: '', stdName: '', kingdeeCode: '', u9Code: '',
            mappingType: '1:1', validFrom: '', validTo: '', status: 'ACTIVE' };
          this.modal = {
            title: m ? '编辑编码映射' : '新增编码映射', model,
            fields: [
              { key: 'objectType', label: '对象类型', type: 'select',
                options: OBJECT_TYPES.map(t => ({ value: t, label: t })) },
              { key: 'stdCode', label: '标准编码', type: 'text', required: true },
              { key: 'stdName', label: '标准名称', type: 'text' },
              { key: 'kingdeeCode', label: '金蝶编码', type: 'text' },
              { key: 'u9Code', label: 'U9 编码', type: 'text' },
              { key: 'mappingType', label: '映射类型', type: 'select', options: [
                { value: '1:1', label: '1:1' }, { value: '1:N', label: '1:N' }, { value: 'N:1', label: 'N:1' }] },
              { key: 'validFrom', label: '生效日期', type: 'date' },
              { key: 'validTo', label: '失效日期', type: 'date' },
              { key: 'status', label: '状态', type: 'select', options: [
                { value: 'ACTIVE', label: '生效' }, { value: 'DISABLED', label: '停用' }] }
            ],
            onSave: async () => {
              const body = { objectType: model.objectType, stdCode: model.stdCode, stdName: model.stdName,
                kingdeeCode: model.kingdeeCode, u9Code: model.u9Code, mappingType: model.mappingType,
                validFrom: model.validFrom || null, validTo: model.validTo || null, status: model.status };
              if (model.id) await this.api('/mdm/mappings/' + model.id, { method: 'PUT', body });
              else await this.api('/mdm/mappings', { method: 'POST', body });
              this.toast('保存成功', 'ok');
              this.loadMdmMappings(this.mdmMappings.pageIndex);
            }
          };
        },

        async deleteMdmMapping(m) {
          this.confirmDelete('确认删除编码映射 ' + m.stdCode + ' ？', async () => {
            await this.api('/mdm/mappings/' + m.id, { method: 'DELETE' });
            this.toast('已删除', 'ok');
            this.loadMdmMappings(this.mdmMappings.pageIndex);
          });
        },

        triggerImport() {
          const el = this.$refs.importFile;
          if (el) (el.$el || el).click();
        },

        async importMdm(ev) {
          const file = ev.target.files && ev.target.files[0];
          ev.target.value = '';
          if (!file) return;
          const fd = new FormData();
          fd.append('file', file);
          try {
            const res = await fetch(API_BASE + '/mdm/import', {
              method: 'POST', headers: { Authorization: 'Bearer ' + this.token }, body: fd
            });
            const json = await res.json();
            if (json.code !== 0) throw new Error(json.message);
            const d = json.data || {};
            this.toast('导入完成：成功 ' + (d.success ?? 0) + ' 条，跳过 ' + (d.skipped ?? 0) + ' 条，失败 ' + (d.failed ?? 0) + ' 条', 'ok');
            this.loadMdmMappings(1);
          } catch (e) { this.toast('导入失败：' + e.message, 'err'); }
        },

        downloadTemplate() {
          this.exportFile('/mdm/template', {}, '主数据编码映射模板.xlsx');
        },

        async loadMdmSummary() {
          const data = await this.api('/mdm/summary').catch(e => { this.toast(e.message, 'err'); return null; });
          if (data) this.mdmSummary = data;
          this.loadMdmTab(1);
        },

        switchMdmTab(tab) {
          this.mdmTab = tab;
          this.loadMdmTab(1);
        },

        async loadMdmTab(pageIndex) {
          const path = { materials: '/mdm/materials', partners: '/mdm/partner-master', employees: '/mdm/employees' }[this.mdmTab];
          const data = await this.api(path, { query: { keyword: this.mdmKeyword, pageIndex: pageIndex || 1, pageSize: 20 } })
            .catch(e => { this.toast(e.message, 'err'); return null; });
          if (data) this.mdmRows = { items: data.items, total: data.total, pageIndex: data.pageIndex, pageSize: data.pageSize };
        },

        /* ---------------- 同步任务 ---------------- */
        async loadJobs() {
          const data = await this.api('/sync-jobs', { query: { keyword: this.filters.jobs.keyword, pageSize: 200 } })
            .catch(e => { this.toast(e.message, 'err'); return null; });
          if (data) this.jobs = { items: data.items, total: data.total, pageIndex: data.pageIndex, pageSize: data.pageSize };
        },

        async openJob(j) {
          const conns = this.connectors.items.length ? this.connectors.items
            : (await this.api('/connectors', { query: { pageSize: 100 } }).catch(() => ({ items: [] }))).items;
          const model = j ? {
            id: j.id, jobCode: j.jobCode, jobName: j.jobName, connectorId: j.connectorId,
            businessObject: j.businessObject, syncMode: j.syncMode, cronExpr: j.cronExpr,
            overlapMinutes: j.overlapMinutes, pageSize: j.pageSize, maxPages: j.maxPages,
            retryCount: j.retryCount, enabled: j.enabled
          } : { id: null, jobCode: '', jobName: '', connectorId: null, businessObject: 'MATERIAL',
            syncMode: 'INCREMENTAL', cronExpr: '0 0/30 * * * ?', overlapMinutes: 5, pageSize: 500,
            maxPages: 100, retryCount: 3, enabled: true };
          this.modal = {
            title: j ? '编辑同步任务' : '新增同步任务', model, wide: true,
            fields: [
              { key: 'jobCode', label: '任务编码', type: 'text', required: true, disabled: !!j },
              { key: 'jobName', label: '任务名称', type: 'text', required: true },
              { key: 'connectorId', label: '数据源', type: 'select',
                options: conns.map(c => ({ value: c.id, label: c.connectorName })) },
              { key: 'businessObject', label: '业务对象', type: 'select',
                options: ['MATERIAL', 'PARTNER', 'ORG', 'EMPLOYEE', 'SALES_ORDER', 'PURCHASE_ORDER', 'STOCK_BILL', 'FINANCE_BILL', 'RECONCILE']
                  .map(b => ({ value: b, label: b })) },
              { key: 'syncMode', label: '同步模式', type: 'select', options: [
                { value: 'INCREMENTAL', label: 'INCREMENTAL' }, { value: 'FULL', label: 'FULL' }] },
              { key: 'cronExpr', label: 'Cron 表达式', type: 'text', placeholder: 'Quartz 6 位，如 0 0/10 * * * ?' },
              { key: 'overlapMinutes', label: '水位线重叠（分钟）', type: 'number' },
              { key: 'pageSize', label: '分页大小', type: 'number' },
              { key: 'maxPages', label: '最大页数', type: 'number' },
              { key: 'retryCount', label: '重试次数', type: 'number' },
              { key: 'enabled', label: '启用', type: 'switch' }
            ],
            onSave: async () => {
              const body = { jobCode: model.jobCode, jobName: model.jobName, connectorId: Number(model.connectorId),
                businessObject: model.businessObject, syncMode: model.syncMode, cronExpr: model.cronExpr,
                overlapMinutes: Number(model.overlapMinutes) || 0, pageSize: Number(model.pageSize) || 500,
                maxPages: Number(model.maxPages) || 100, retryCount: Number(model.retryCount) || 3, enabled: !!model.enabled };
              if (model.id) await this.api('/sync-jobs/' + model.id, { method: 'PUT', body });
              else await this.api('/sync-jobs', { method: 'POST', body });
              this.toast('保存成功，调度已刷新', 'ok');
              this.loadJobs();
            }
          };
        },

        async runJob(j) {
          try {
            const data = await this.api('/sync-jobs/' + j.id + '/run', { method: 'POST', body: { ignoreWatermark: false } });
            this.toast('已触发批次 ' + data.batchNo, 'ok');
            setTimeout(() => { if (this.page === 'batches') this.loadBatches(1); }, 1200);
          } catch (e) { this.toast(e.message, 'err'); }
        },

        async stopJob(j) {
          try {
            await this.api('/sync-jobs/' + j.id + '/stop', { method: 'POST' });
            this.toast('已发送终止标记', 'ok');
          } catch (e) { this.toast(e.message, 'err'); }
        },

        async toggleJob(j) {
          try {
            await this.api('/sync-jobs/' + j.id + '/status', { method: 'PUT', body: { enabled: !j.enabled } });
            this.toast('任务状态已更新', 'ok');
            this.loadJobs();
          } catch (e) { this.toast(e.message, 'err'); }
        },

        async openWatermark(j) {
          const data = await this.api('/sync-jobs/' + j.id + '/watermark').catch(() => null);
          const value = data && (data.watermarkValue || (data.watermark && data.watermark.watermarkValue));
          const local = value ? this.toLocalInput(value) : '';
          this.modal = {
            title: '水位线 · ' + j.jobName,
            model: { current: data ? JSON.stringify(data, null, 2) : '（无水位线记录）', value: local, reason: '' },
            fields: [
              { key: 'current', label: '当前水位线', type: 'static' },
              { key: 'value', label: '调整为目标时间', type: 'text', placeholder: 'YYYY-MM-DDTHH:mm' },
              { key: 'reason', label: '调整原因', type: 'text', required: true }
            ],
            onSave: async () => {
              if (!this.modal.model.value) throw new Error('请填写目标时间');
              await this.api('/sync-jobs/' + j.id + '/watermark', { method: 'PUT', body: {
                watermarkValue: new Date(this.modal.model.value).toISOString(),
                reason: this.modal.model.reason } });
              this.toast('水位线已调整', 'ok');
              this.loadJobs();
            }
          };
        },

        toLocalInput(v) {
          const d = new Date(v);
          if (isNaN(d.getTime())) return '';
          const p = n => String(n).padStart(2, '0');
          return d.getFullYear() + '-' + p(d.getMonth() + 1) + '-' + p(d.getDate()) + 'T' + p(d.getHours()) + ':' + p(d.getMinutes());
        },

        /* ---------------- 批次 ---------------- */
        async loadBatches(pageIndex) {
          const f = this.filters.batches;
          const data = await this.api('/sync-batches', { query: {
            batchNo: f.batchNo, status: f.status, pageIndex: pageIndex || 1, pageSize: 20 } })
            .catch(e => { this.toast(e.message, 'err'); return null; });
          if (data) this.batches = { items: data.items, total: data.total, pageIndex: data.pageIndex, pageSize: data.pageSize };
        },

        async openBatch(batchNo) {
          try { this.batchDetail = await this.api('/sync-batches/' + batchNo); }
          catch (e) { this.toast(e.message, 'err'); }
        },

        /* ---------------- 异常 ---------------- */
        async loadErrors(pageIndex) {
          const data = await this.api('/sync-errors', { query: {
            batchNo: this.filters.errors.batchNo, pageIndex: pageIndex || 1, pageSize: 20 } })
            .catch(e => { this.toast(e.message, 'err'); return null; });
          if (data) this.errors = { items: data.items, total: data.total, pageIndex: data.pageIndex, pageSize: data.pageSize };
        },

        async retryError(e) {
          try {
            await this.api('/sync-errors/' + e.id + '/retry', { method: 'POST' });
            this.toast('重试成功', 'ok');
            this.loadErrors(this.errors.pageIndex);
          } catch (err) { this.toast(err.message, 'err'); }
        },

        async batchRetry() {
          try {
            const data = await this.api('/sync-errors', { query: { batchNo: this.filters.errors.batchNo, retried: false, pageSize: 200 } });
            const ids = (data.items || []).filter(x => !x.retried).map(x => x.id);
            if (!ids.length) { this.toast('没有待重试的异常记录'); return; }
            const r = await this.api('/sync-errors/batch-retry', { method: 'POST', body: { ids } });
            this.toast('批量重试：成功 ' + r.success + ' 条，失败 ' + r.failed + ' 条', r.failed ? 'err' : 'ok');
            this.loadErrors(this.errors.pageIndex);
          } catch (e) { this.toast(e.message, 'err'); }
        },

        /* ---------------- 标准单据 ---------------- */
        async loadOrders(pageIndex) {
          const f = this.filters.orders;
          const data = await this.api('/standard-orders', { query: {
            billType: f.billType, sourceSystem: f.sourceSystem, billNo: f.billNo,
            pageIndex: pageIndex || 1, pageSize: 20 } })
            .catch(e => { this.toast(e.message, 'err'); return null; });
          if (data) this.orders = { items: data.items, total: data.total, pageIndex: data.pageIndex, pageSize: data.pageSize };
        },

        async openOrder(id) {
          try { this.orderDetail = await this.api('/standard-orders/' + id); }
          catch (e) { this.toast(e.message, 'err'); }
        },

        /* ---------------- 对账 ---------------- */
        async loadReconcile(pageIndex) {
          const f = this.filters.reconcile;
          const data = await this.api('/reconciliation', { query: {
            period: f.period, matchStatus: f.matchStatus, pageIndex: pageIndex || 1, pageSize: 20 } })
            .catch(e => { this.toast(e.message, 'err'); return null; });
          if (data) {
            this.reconcile = { items: data.items, total: data.total, pageIndex: data.pageIndex, pageSize: data.pageSize };
            const s = data.stats || {};
            this.reconcileStats = { MATCHED: s.matched || 0, AMOUNT_DIFF: s.amountDiff || 0,
              MISSING_FIN: s.missingFin || 0, MISSING_BIZ: s.missingBiz || 0 };
          }
        },

        async recalc() {
          try {
            await this.api('/reconciliation/recalc', { method: 'POST' });
            this.toast('对账已重新计算', 'ok');
            this.loadReconcile(1);
          } catch (e) { this.toast(e.message, 'err'); }
        },

        /* ---------------- 应用 ---------------- */
        async loadApps(pageIndex) {
          const data = await this.api('/apps', { query: {
            keyword: this.filters.apps.keyword, pageIndex: pageIndex || 1, pageSize: 20 } })
            .catch(e => { this.toast(e.message, 'err'); return null; });
          if (data) this.apps = { items: data.items, total: data.total, pageIndex: data.pageIndex, pageSize: data.pageSize };
        },

        async openApp(a) {
          if (!this.permissions.items.length) await this.loadPermissions();
          await this.ensureOrgOptions();
          const permOptions = this.permissions.items
            .filter(p => p.permType === 'API' || p.permType === 'BUTTON')
            .map(p => ({ value: p.permCode, label: p.permCode }));
          const model = a ? {
            id: a.id, appName: a.appName, permCodes: (a.permCodes || []).slice(),
            orgScope: a.orgScope, orgIds: (a.orgIds || []).slice(), status: a.status,
            expireAt: a.expireAt ? String(a.expireAt).slice(0, 10) : '', resetSecret: false
          } : { id: null, appName: '', permCodes: ['standarddata:view'], orgScope: 'CUSTOM', orgIds: [],
            status: 'ACTIVE', expireAt: '', resetSecret: false };
          this.modal = {
            title: a ? '编辑应用' : '新增应用', model, wide: true,
            fields: [
              { key: 'appName', label: '应用名称', type: 'text', required: true },
              { key: 'permCodes', label: '授权权限码', type: 'checkboxGroup', options: permOptions },
              { key: 'orgScope', label: '组织范围', type: 'select', options: [
                { value: 'ALL', label: '全部组织' }, { value: 'CUSTOM', label: '自定义' }] },
              { key: 'orgIds', label: '授权组织', type: 'checkboxGroup',
                options: this.orgsFlat.map(o => ({ value: o.id, label: o.orgName })), showIf: m => m.orgScope === 'CUSTOM' },
              { key: 'status', label: '状态', type: 'select', options: [
                { value: 'ACTIVE', label: '启用' }, { value: 'DISABLED', label: '停用' }] },
              { key: 'expireAt', label: '到期日（可空）', type: 'date' },
              { key: 'resetSecret', label: '重置密钥', type: 'switch', showIf: () => !!a, hint: '勾选后生成新密钥，旧密钥立即失效' }
            ],
            onSave: async () => {
              const body = { appName: model.appName, permCodes: model.permCodes, orgScope: model.orgScope,
                orgIds: model.orgScope === 'CUSTOM' ? model.orgIds : [], status: model.status,
                expireAt: model.expireAt || null, resetSecret: !!model.resetSecret };
              if (model.id) {
                const r = await this.api('/apps/' + model.id, { method: 'PUT', body });
                if (r && r.appSecret) this.showSecret(r);
                else this.toast('保存成功', 'ok');
              } else {
                const r = await this.api('/apps', { method: 'POST', body });
                this.showSecret(r);
              }
              this.loadApps(this.apps.pageIndex);
            }
          };
        },

        showSecret(r) {
          this.modal = {
            title: '应用密钥（仅展示一次）',
            model: { appKey: r.appKey, appSecret: r.appSecret || '已重置，请查看返回', notice: r.notice || '' },
            fields: [
              { key: 'appKey', label: 'AppKey', type: 'static' },
              { key: 'appSecret', label: 'AppSecret', type: 'static' },
              { key: 'notice', label: '提示', type: 'static' }
            ],
            onSave: async () => { this.toast('请立即转存密钥', 'ok'); }
          };
        },

        async deleteApp(a) {
          this.confirmDelete('确认删除应用 ' + a.appName + ' ？', async () => {
            await this.api('/apps/' + a.id, { method: 'DELETE' });
            this.toast('已删除', 'ok');
            this.loadApps(this.apps.pageIndex);
          });
        },

        async openSubs(a) {
          const items = await this.api('/apps/' + a.id + '/subscriptions').catch(() => []);
          this.subsModal = { app: a, items: items || [],
            form: { topic: 'STANDARD_ORDER', callbackUrl: 'http://localhost:5080/mock-erp/callback' } };
        },

        async addSubscription() {
          try {
            await this.api('/apps/' + this.subsModal.app.id + '/subscriptions', { method: 'POST', body: {
              topic: this.subsModal.form.topic, callbackUrl: this.subsModal.form.callbackUrl,
              batchGranularity: 'BATCH', retryMax: 3, enabled: true } });
            this.toast('订阅已新增', 'ok');
            this.openSubs(this.subsModal.app);
            this.loadApps(this.apps.pageIndex);
          } catch (e) { this.toast(e.message, 'err'); }
        },

        async toggleSubscription(s) {
          try {
            await this.api('/apps/subscriptions/' + s.id, { method: 'PUT', body: {
              topic: s.topic, callbackUrl: s.callbackUrl, batchGranularity: s.batchGranularity || 'BATCH',
              retryMax: 3, enabled: !s.enabled } });
            this.toast('订阅状态已更新', 'ok');
            this.openSubs(this.subsModal.app);
          } catch (e) { this.toast(e.message, 'err'); }
        },

        async deleteSubscription(s) {
          this.confirmDelete('确认删除订阅？', async () => {
            await this.api('/apps/subscriptions/' + s.id, { method: 'DELETE' });
            this.toast('已删除', 'ok');
            this.openSubs(this.subsModal.app);
          });
        },

        async openLogs(a) {
          const data = await this.api('/apps/' + a.id + '/logs', { query: { pageIndex: 1, pageSize: 50 } }).catch(() => ({ items: [] }));
          this.logsModal = { app: a, items: data.items || [] };
        },

        /* ---------------- 个人中心 ---------------- */
        async loadProfile() {
          const data = await this.api('/auth/me').catch(e => { this.toast(e.message, 'err'); return null; });
          if (data) this.profile = data;
        },

        async changePassword() {
          if (!this.pwd.oldPassword || !this.pwd.newPassword) { this.toast('请填写原密码与新密码', 'err'); return; }
          if (this.pwd.newPassword !== this.pwd.confirm) { this.toast('两次输入的新密码不一致', 'err'); return; }
          try {
            await this.api('/auth/change-password', { method: 'POST', body: {
              oldPassword: this.pwd.oldPassword, newPassword: this.pwd.newPassword } });
            this.toast('密码已修改，请重新登录', 'ok');
            this.clearSession();
            this.loadCaptcha();
          } catch (e) { this.toast(e.message, 'err'); }
        },

        /* ---------------- 弹窗 ---------------- */
        closeModal() { this.modal = null; },

        async saveModal() {
          if (!this.modal) return;
          this.modal.saving = true;
          try {
            await this.modal.onSave();
            this.modal = null;
          } catch (e) {
            this.toast(e.message || '操作失败', 'err');
          } finally {
            if (this.modal) this.modal.saving = false;
          }
        },

        /* ---------------- 导出 ---------------- */
        async exportFile(path, params, filename) {
          try {
            const res = await fetch(API_BASE + path + this.buildQuery(params), {
              headers: { Authorization: 'Bearer ' + this.token }
            });
            if (!res.ok) {
              let msg = '导出失败';
              try { const j = await res.json(); msg = j.message || msg; } catch (e) { /* 忽略 */ }
              throw new Error(msg);
            }
            const blob = await res.blob();
            const url = URL.createObjectURL(blob);
            const a = document.createElement('a');
            a.href = url; a.download = filename;
            document.body.appendChild(a); a.click(); a.remove();
            setTimeout(() => URL.revokeObjectURL(url), 3000);
          } catch (e) { this.toast(e.message, 'err'); }
        }
      }
    };
  };

  /* ---------- 组件：内联图标 ---------- */
  const NavIcon = {
    props: { name: { type: String, default: '' } },
    setup(props) {
      return () => {
        const body = ICONS[props.name] || '';
        return h('svg', {
          viewBox: '0 0 24 24', width: 16, height: 16, fill: 'none', stroke: 'currentColor',
          'stroke-width': 1.8, 'stroke-linecap': 'round', 'stroke-linejoin': 'round',
          'aria-hidden': 'true', innerHTML: body
        });
      };
    }
  };

  /* ---------- 组件：卡片（标题 + 口径提示 + 灰色筛选条） ---------- */
  const PageCard = {
    props: { title: { type: String, default: '' }, hint: { type: String, default: '' } },
    setup(props, { slots }) {
      return () => h(A.Card, { class: 'page-card', bordered: true }, {
        title: () => (props.hint
          ? [h('span', props.title), h('span', { class: 'card-hint' }, props.hint)]
          : h('span', props.title)),
        extra: slots.extra,
        default: slots.default
      });
    }
  };

  const app = Vue.createApp(window.createDataHubApp());
  app.use(A);
  app.component('nav-icon', NavIcon);
  app.component('page-card', PageCard);
  app.mount('#app');
})();
