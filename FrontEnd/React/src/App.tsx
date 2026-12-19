import { useMenuUpdates } from "./services/useMenuUpdates";
import { useEffect, useMemo, useState } from "react";
import {
  apiBaseUrl,
  getMenuDishes,
} from "./services/api";
import { Link, Navigate, NavLink, Outlet, Route, Routes, useLocation, useNavigate } from "react-router-dom";
import type { ReactNode } from "react";
import AdminDishesPage from "./AdminDishesPage";
import AdminOrderHistoryPage from "./AdminOrderHistoryPage";
import DailyReportsPage from "./DailyReportsPage";
import PreparationTimeReportsPage from "./PreparationTimeReportsPage";
import SalesReportsPage from "./SalesReportsPage";
import { AcceptInvitationPage, StaffLoginPage, StaffManagementPage } from "./StaffAccessPage";
import { WaiterTablesPage } from "./RestaurantConfigurationPanel";
import RestaurantSettingsPage from "./RestaurantSettingsPage";
import ChefAvailabilityPage from "./ChefAvailabilityPage";
import KitchenStationsPage from "./KitchenStationsPage";
import { formatPrice } from "./services/currency";
import WaiterOrderPage from "./WaiterOrderPage";
import KitchenOrdersPage from "./KitchenOrdersPage";
import ReceptionReservationsPage from "./ReceptionReservationsPage";
import { useAuth } from "./services/AuthContext";
import "./waiter-sidebar-navigation.css";


type MenuDish = {
  id: number;
  name: string;
  description: string;
  category: string;
  price: number;
  imageUrl: string | null;
    isAvailable: boolean;
    ingredients: string[];
};

const categoryOptions = ["All", "Pasta", "Pizza", "Soups", "Salads", "Mains", "Desserts", "Drinks"] as const;

const normalizeCategoryName = (category: string) => {
  const normalized = category.trim();

  switch (normalized.toLowerCase()) {
    case "pasta":
      return "Pasta";
    case "pizza":
      return "Pizza";
    case "soup":
    case "soups":
      return "Soups";
    case "salad":
    case "salads":
      return "Salads";
    case "main":
    case "mains":
      return "Mains";
    case "dessert":
    case "desserts":
      return "Desserts";
    case "drink":
    case "drinks":
      return "Drinks";
    default:
      return normalized || "Other";
  }
};

type DishArt =
  | "pasta"
  | "soup"
  | "main"
  | "salad"
  | "pizza"
  | "dessert"
  | "starter";

const dishArtByName: Record<string, DishArt> = {
  Carbonara: "pasta",
  "Tomato Soup": "soup",
  "Grilled Chicken": "main",
  "House Salad": "salad",
  "Margherita Pizza": "pizza",
  "Grilled Salmon": "main",
  "Mushroom Risotto": "main",
  "Caesar Salad": "salad",
  Cheesecake: "dessert",
  "Garlic Bread": "starter",
  "Beef Steak": "main",
  "Lemon Tart": "dessert",
};

type StaffRole =
  | "PlatformAdmin"
  | "Administrator"
  | "Reception Manager"
  | "Waiter"
  | "Chef";

function defaultWorkspace(role: string | undefined): string {
  if (role === "PlatformAdmin") return "/admin/staff";
  if (role === "Waiter") return "/waiter/orders";
  if (role === "Administrator") return "/admin/order-history";
  if (role === "Chef") return "/chef/orders";
  if (role === "Reception Manager") return "/reception/reservations";

  return "/admin/staff";
}

function ProtectedRoute({
  allowedRoles,
  children,
}: {
  allowedRoles: StaffRole[];
  children: ReactNode;
}) {
  const { account, status, sessionMessage, refreshAccount } = useAuth();
  const location = useLocation();

  if (status === "loading") {
    return <div className="admin-loading" role="status" aria-busy="true">Checking your session...</div>;
  }

  if (status === "error") {
    return (
      <main className="page admin-page">
        <section className="staff-card" role="alert">
          <h1>Could not verify your session</h1>
          <p>Check your connection and try again.</p>
          <button type="button" className="primary-button" onClick={() => void refreshAccount()}>
            Try again
          </button>
        </section>
      </main>
    );
  }

  if (status !== "authenticated" || !account) {
    const signedOut = sessionMessage?.toLowerCase().includes("signed out") ?? false;
    return (
      <Navigate
        to="/login"
        replace
        state={{
          ...(!signedOut && {
            returnTo: `${location.pathname}${location.search}${location.hash}`,
          }),
          authMessage: sessionMessage ?? "Sign in to continue to that workspace.",
        }}
      />
    );
  }

  if (!allowedRoles.some((role) => role === account.role)) {
    return (
      <Navigate
        to={defaultWorkspace(account.role)}
        replace
        state={{ authMessage: `Your ${account.role ?? "current"} role cannot open that workspace.` }}
      />
    );
  }

  return children;
}

function protect(allowedRoles: StaffRole[], element: ReactNode) {
  return <ProtectedRoute allowedRoles={allowedRoles}>{element}</ProtectedRoute>;
}

function MenuPage() {
  const [dishes, setDishes] = useState<MenuDish[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [selectedCategory, setSelectedCategory] = useState<(typeof categoryOptions)[number]>("All");
  const [recentlyUnavailable, setRecentlyUnavailable] = useState<MenuDish | null>(null);

  const loadMenu = async (showLoading = true): Promise<boolean> => {
    if (showLoading) {
      setLoading(true);
    }
    setError(null);

    try {
      const response = await getMenuDishes();
      const availableDishes = response
        .filter((dish) => dish.isAvailable)
        .map((dish) => ({
          id: dish.id,
          name: dish.name,
          description: dish.description ?? "Chef's special",
          category: dish.category,
          price: dish.price,
          imageUrl: dish.imageUrl,
            isAvailable: true,
            ingredients: dish.ingredients ?? [],
        }));
      const availableIds = new Set(availableDishes.map((dish) => dish.id));
      const dishThatBecameUnavailable = dishes.find((dish) => !availableIds.has(dish.id));

      setDishes(availableDishes);
      setRecentlyUnavailable(
        dishThatBecameUnavailable
          ? { ...dishThatBecameUnavailable, isAvailable: false }
          : null,
      );
      return true;
    } catch (caughtError) {
      setError(
        caughtError instanceof Error
          ? caughtError.message
          : "An unexpected error occurred while loading the menu.",
      );
      return false;
    } finally {
      if (showLoading) {
        setLoading(false);
      }
    }
  };

  useEffect(() => {
    void loadMenu();
  }, []);

  useMenuUpdates(() => {
    void loadMenu(false);
  });

  const visibleDishes = useMemo(() => {
    if (selectedCategory === "All") {
      return dishes;
    }

    return dishes.filter((dish) => normalizeCategoryName(dish.category) === selectedCategory);
  }, [dishes, selectedCategory]);

  const displayDishes = visibleDishes;

  

  return (
    <div className="app-shell">
      <main className="page">
        <section className="hero-panel">
          <div className="hero-copy">
            <p className="eyebrow">WELCOME TO</p>
            <h1>PLATE Restaurant</h1>
            <p className="subtitle">Explore our menu by category</p>
          </div>
        </section>

        <section className="category-strip" aria-label="Dish categories">
          <span className="category-label">CATEGORIES</span>
          {categoryOptions.map((category) => (
            <button
              key={category}
              type="button"
              className={`category-pill ${selectedCategory === category ? "active" : ""}`}
              onClick={() => setSelectedCategory(category)}
            >
              {category}
            </button>
          ))}
        </section>

        <section className="menu-header">
          <h2>Available dishes</h2>
        </section>

        {loading ? (
          <div className="loading-grid" aria-live="polite" aria-busy="true">
            {Array.from({ length: 6 }).map((_, index) => (
              <div key={index} className="card skeleton-card">
                <div className="skeleton-art" />
                <div className="skeleton-line narrow" />
                <div className="skeleton-line" />
                <div className="skeleton-row">
                  <div className="skeleton-line price" />
                  <div className="skeleton-button" />
                </div>
              </div>
            ))}
          </div>
        ) : error && dishes.length === 0 ? (
          <div className="error-panel">
            <div className="error-badge">!</div>
            <h3>Could not load menu</h3>
            <p>{error}</p>
            <button type="button" className="primary-button" onClick={() => void loadMenu()}>
              Try again
            </button>
          </div>
        ) : displayDishes.length === 0 ? (
          <div className="empty-panel" role="status">
            <div className="empty-badge" aria-hidden="true">~</div>
            <h3>No dishes available</h3>
            <p>There are currently no available dishes in this category. Please check back soon.</p>
            <button type="button" className="primary-button" onClick={() => setSelectedCategory("All")}>
              Show all dishes
            </button>
          </div>
        ) : (
          <>
            {recentlyUnavailable && (
              <div className="availability-notice" role="status">
                <strong>Availability changed</strong>
                <b>{recentlyUnavailable.name} is no longer available.</b>
                  <p>The menu has updated automatically. This dish is no longer available.</p>
              </div>
            )}
            {error && (
              <div className="refresh-error" role="alert">
                <span>Could not refresh the menu. Your last loaded menu is still shown. {error}</span>
                <button type="button" onClick={() => void loadMenu()}>Try again</button>
              </div>
            )}
            <div className="dish-grid">
              {displayDishes.map((dish) => (
                <article key={dish.id} className={`dish-card ${dish.isAvailable ? "" : "unavailable-card"}`}>
                  <div className={`dish-art food-${dishArtByName[dish.name] ?? "main"}`}>
                    <span className="dish-shadow" />
                    <span className="dish-plate" />
                    {dish.imageUrl && (
                      <img
                        className="dish-photo"
                        src={`${apiBaseUrl}${dish.imageUrl}`}
                        alt={dish.name}
                        onError={(event) => {
                          event.currentTarget.hidden = true;
                        }}
                      />
                    )}
                  </div>
                  <div className="dish-content">
                    <div className="dish-meta">
                      <div className="dish-category">{normalizeCategoryName(dish.category)}</div>
                      <h3>{dish.name}</h3>
                              <p>{dish.description}</p>
                              {dish.ingredients.length > 0 && (
                                  <p className="dish-ingredients">
                                      <strong>Ingredients:</strong>{" "}
                                      {dish.ingredients.join(", ")}
                                  </p>
                              )}
                    </div>
                    <div className="dish-footer">
                      <span className="price">{formatPrice(dish.price)}</span>
                      <span className={`availability-badge ${dish.isAvailable ? "available" : "unavailable"}`}>
                        <span className="availability-dot" aria-hidden="true" />
                        {dish.isAvailable ? "Available" : "Unavailable"}
                      </span>
                    </div>
                  </div>
                </article>
              ))}
            </div>
          </>
        )}

      </main>
    </div>
  );
}

function normalizeRole(role?: string | null): StaffRole | "Unknown" {
  const normalized = role?.trim();
  if (!normalized) return "Unknown";

  const key = normalized.toLowerCase();
  if (key === "platformadmin") return "PlatformAdmin";
  if (key === "waiter") return "Waiter";
  if (key === "chef") return "Chef";
  if (key === "administrator") return "Administrator";
  if (key === "reception manager") return "Reception Manager";
  return "Unknown";
}

function StaffWorkspaceLayout() {
  const navigate = useNavigate();
  const location = useLocation();
  const { account, signOut: signOutFromContext } = useAuth();

  const role = normalizeRole(account?.role);
  const navigation = role === "Chef"
    ? [
      { label: "Kitchen orders", path: "/chef/orders" },
      { label: "Dish availability", path: "/chef/availability" },
    ]
    : role === "Waiter"
      ? [
        { label: "My tables", path: "/waiter/tables" },
        { label: "Create orders", path: "/waiter/orders" },
      ]
      : role === "Reception Manager"
        ? [
          { label: "Reservations", path: "/reception/reservations" },
          { label: "Menu management", path: "/admin/dishes" },
        ]
      : [
        { label: "Menu management", path: "/admin/dishes" },
        ...(["Administrator", "PlatformAdmin"].includes(role) ? [
          { label: "Reports", path: "/admin/reports" },
          { label: "Daily reports", path: "/admin/daily-reports" },
          ...(role === "Administrator" ? [{ label: "Preparation time", path: "/admin/preparation-times" }] : []),
          { label: "Order history", path: "/admin/order-history" },
          { label: "History by waiter", path: "/admin/waiter-order-history" },
        ] : []),
        ...(role === "Administrator" ? [{ label: "Kitchen stations", path: "/admin/stations" }] : []),
        { label: "Staff and access", path: "/admin/staff" },
        { label: "Settings", path: "/admin/settings" },
      ];

  const signOut = () => {
    void signOutFromContext().then(() => navigate("/login", { replace: true }));
  };

  return (
    <div className="staff-workspace-shell">
      <aside className="admin-sidebar staff-shared-sidebar">
        <Link className="admin-brand" to="/" aria-label="Plate restaurant customer menu">
          <strong>PLATE</strong>
          <span>RESTAURANT OPERATIONS</span>
        </Link>
        {role === "Waiter" ? (
          <nav className="waiter-sidebar-navigation" aria-label="Waiter workspace navigation">
            <div className="waiter-sidebar-group">
              <div className="admin-sidebar-label waiter-sidebar-section-label">TABLES</div>
              <NavLink
                end
                className={({ isActive }) => `admin-sidebar-link${isActive ? " active" : ""}`}
                to="/waiter/tables"
              >
                My tables
              </NavLink>
            </div>

            <div className="waiter-sidebar-group">
              <div className="admin-sidebar-label waiter-sidebar-section-label">ORDER MANAGEMENT</div>
              {[
                { label: "New order", path: "/waiter/orders#waiter-new-order", hash: "#waiter-new-order" },
                { label: "Active orders", path: "/waiter/orders#waiter-active-orders", hash: "#waiter-active-orders" },
              ].map((item) => {
                const isActive = location.pathname === "/waiter/orders" && (location.hash === item.hash || (!location.hash && item.hash === "#waiter-new-order"));
                return (
                  <Link
                    key={item.path}
                    className={`admin-sidebar-link${isActive ? " active" : ""}`}
                    to={item.path}
                    aria-current={isActive ? "page" : undefined}
                  >
                    {item.label}
                  </Link>
                );
              })}
            </div>

            <div className="waiter-sidebar-group">
              <div className="admin-sidebar-label waiter-sidebar-section-label">HISTORY</div>
              <Link
                className={`admin-sidebar-link${location.pathname === "/waiter/orders" && location.hash === "#waiter-order-history" ? " active" : ""}`}
                to="/waiter/orders#waiter-order-history"
                aria-current={location.pathname === "/waiter/orders" && location.hash === "#waiter-order-history" ? "page" : undefined}
              >
                Order history
              </Link>
            </div>

            <div className="waiter-sidebar-group">
              <div className="admin-sidebar-label waiter-sidebar-section-label">PAYMENTS</div>
              <Link
                className={`admin-sidebar-link${location.pathname === "/waiter/orders" && location.hash === "#waiter-billing" ? " active" : ""}`}
                to="/waiter/orders#waiter-billing"
                aria-current={location.pathname === "/waiter/orders" && location.hash === "#waiter-billing" ? "page" : undefined}
              >
                Bills &amp; payments
              </Link>
            </div>
          </nav>
        ) : (
          <>
            <div className="admin-sidebar-label">{role === "Unknown" ? "WORKSPACE" : `${role.toUpperCase()} WORKSPACE`}</div>
            {navigation.map((item) => (
              <NavLink
                key={item.path}
                className={({ isActive }) => `admin-sidebar-link${isActive ? " active" : ""}`}
                to={item.path}
              >
                {item.label}
              </NavLink>
            ))}
          </>
        )}
        <Link className="admin-sidebar-link" to="/">Customer menu</Link>
        <div className="admin-profile">
          <span className="admin-avatar" aria-hidden="true">
            {(account?.userName?.slice(0, 2) || "ST").toUpperCase()}
          </span>
          <span>
            <strong>{account?.userName || "Signed in"}</strong>
            <small>{account?.role || "Staff account"}</small>
          </span>
          <button type="button" className="staff-sidebar-signout" onClick={signOut}>Sign out</button>
        </div>
      </aside>
      <div className="staff-workspace-content">
        <Outlet />
      </div>
    </div>
  );
}

function App() {
  return (
    <Routes>
      <Route path="/" element={<MenuPage />} />
      <Route path="/login" element={<StaffLoginPage />} />
      <Route path="/menu" element={<MenuPage />} />
      <Route element={<StaffWorkspaceLayout />}>
        <Route path="/admin/dishes" element={protect(["PlatformAdmin", "Administrator", "Reception Manager"], <AdminDishesPage />)} />
        <Route path="/admin/order-history" element={protect(["Administrator", "PlatformAdmin"], <AdminOrderHistoryPage />)} />
        <Route path="/admin/stations" element={protect(["Administrator"], <KitchenStationsPage />)} />
        <Route path="/admin/daily-reports" element={protect(["Administrator", "PlatformAdmin"], <DailyReportsPage />)} />
        <Route path="/admin/preparation-times" element={protect(["Administrator"], <PreparationTimeReportsPage />)} />
        <Route path="/admin/reports" element={protect(["Administrator", "PlatformAdmin"], <SalesReportsPage />)} />
        <Route path="/admin/waiter-order-history" element={protect(["Administrator", "PlatformAdmin"], <AdminOrderHistoryPage />)} />
        <Route path="/admin" element={<Navigate to="/admin/order-history" replace />} />
        <Route path="/admin/staff" element={protect(["PlatformAdmin", "Administrator", "Reception Manager"], <StaffManagementPage />)} />
        <Route path="/admin/settings" element={protect(["PlatformAdmin", "Administrator", "Reception Manager"], <RestaurantSettingsPage />)} />
        <Route path="/chef/availability" element={protect(["Chef"], <ChefAvailabilityPage />)} />
        <Route path="/chef/menu" element={protect(["Chef"], <ChefAvailabilityPage />)} />
        <Route path="/chef/orders" element={protect(["Chef"], <KitchenOrdersPage />)} />
        <Route path="/waiter/orders" element={protect(["Waiter"], <WaiterOrderPage />)} />
        <Route path="/waiter/tables" element={protect(["Waiter"], <WaiterTablesPage />)} />
        <Route path="/reception/reservations" element={protect(["Reception Manager", "Administrator", "PlatformAdmin"], <ReceptionReservationsPage />)} />
      </Route>
      <Route path="/invitations/accept" element={<AcceptInvitationPage />} />
      <Route path="/register" element={<AcceptInvitationPage />} />
      <Route path="*" element={<Navigate to="/login" replace />} />
      <Route path="/platform-admin"element={protect(["PlatformAdmin"], <PlatformAdminPage />)}/>
    </Routes>
  );
}
function PlatformAdminPage() {
  const { account, signOut } = useAuth();

  return (
    <main className="page admin-page">
      <section className="staff-card">
        <p className="eyebrow">PLATFORM MANAGEMENT</p>

        <h1>Platform Admin Dashboard</h1>

        <p>
          Welcome, {account?.userName}.
        </p>

        <p>
          You are signed in with PlatformAdmin permissions.
        </p>

        <button
          type="button"
          className="secondary-button"
          onClick={() => void signOut()}
        >
          Sign out
        </button>
      </section>
    </main>
  );
}
export default App;
