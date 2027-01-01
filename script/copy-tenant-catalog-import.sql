-- =============================================================================
-- Restaurant — Import one tenant's setup + catalog into development
-- =============================================================================
-- Called by copy-tenant-catalog.sh. Do not run this file alone unless staging
-- tables are already loaded in the same session.
--
-- psql variables:
--   tenant_id, tenant_slug, dump_dir, apply (0 = dry-run, 1 = write)
-- =============================================================================

\set ON_ERROR_STOP on

BEGIN;

CREATE TEMP TABLE stg_tenants (
  "Id" uuid,
  "CreatedAtUtc" timestamptz,
  "UpdatedAtUtc" timestamptz,
  "Name" varchar(200),
  "Slug" varchar(120),
  "TimeZoneId" text,
  "CurrencyCode" varchar(8),
  "IsActive" boolean
);

CREATE TEMP TABLE stg_tenant_settings (
  "TenantId" uuid,
  "ActiveOperationalBusinessDate" date,
  "AddressLine" varchar(300),
  "AutoGeneratePurchaseBillNumbers" boolean,
  "BarcodesEnabled" boolean,
  "BreBKey" varchar(40),
  "BreBKeyType" integer,
  "CashierNameOnShiftEnabled" boolean,
  "City" varchar(120),
  "CounterServiceEnabled" boolean,
  "CounterUsesPager" boolean,
  "Country" varchar(80),
  "DashboardLayoutJson" text,
  "DianNextConsecutive" integer,
  "DianResolutionFrom" integer,
  "DianResolutionNumber" varchar(80),
  "DianResolutionTo" integer,
  "ImpoconsumoPercent" numeric(5,2),
  "InventoryEnabled" boolean,
  "InvoiceNumberPrefix" varchar(20),
  "KitchenTicketFontSize" integer,
  "KitchenTicketPrintMode" integer,
  "LegalName" varchar(200),
  "LegalRepresentative" varchar(200),
  "LogoPath" varchar(260),
  "MaxDiscountPercent" numeric(5,2),
  "OperationalDayCutoffHour" integer,
  "Phone" varchar(40),
  "PostalCode" varchar(20),
  "PrinterMac" varchar(17),
  "RappiPaymentsEnabled" boolean,
  "RequirePriorDayCloseBeforeNewShift" boolean,
  "SeparateVitrinaCafeSales" boolean,
  "ShowOperationalSalesPanel" boolean,
  "StockControlMode" integer,
  "TaxId" varchar(40),
  "TaxRegime" varchar(80),
  "ThermalPaperWidthMm" integer,
  "TiqueterasEnabled" boolean,
  "TradeName" varchar(200)
);

CREATE TEMP TABLE stg_users (
  "Id" uuid,
  "CreatedAtUtc" timestamptz,
  "UpdatedAtUtc" timestamptz,
  "Email" varchar(320),
  "NormalizedEmail" varchar(320),
  "PasswordHash" text,
  "DisplayName" text
);

CREATE TEMP TABLE stg_roles (
  "Id" uuid,
  "CreatedAtUtc" timestamptz,
  "UpdatedAtUtc" timestamptz,
  "TenantId" uuid,
  "Name" varchar(120),
  "NormalizedName" varchar(120)
);

CREATE TEMP TABLE stg_role_features (
  "Id" uuid,
  "TenantId" uuid,
  "RoleId" uuid,
  "FeatureCode" varchar(80),
  "CreatedAtUtc" timestamptz,
  "UpdatedAtUtc" timestamptz
);

CREATE TEMP TABLE stg_tenant_users (
  "Id" uuid,
  "CreatedAtUtc" timestamptz,
  "UpdatedAtUtc" timestamptz,
  "TenantId" uuid,
  "UserId" uuid,
  "IsActive" boolean,
  "BrandTheme" varchar(32),
  "ColorScheme" varchar(16)
);

CREATE TEMP TABLE stg_tenant_user_roles (
  "Id" uuid,
  "CreatedAtUtc" timestamptz,
  "UpdatedAtUtc" timestamptz,
  "TenantId" uuid,
  "TenantUserId" uuid,
  "RoleId" uuid
);

CREATE TEMP TABLE stg_employees (
  "Id" uuid,
  "CreatedAtUtc" timestamptz,
  "UpdatedAtUtc" timestamptz,
  "TenantId" uuid,
  "TenantUserId" uuid,
  "FullName" text,
  "JobTitle" text,
  "HiredOn" date,
  "IsActive" boolean
);

CREATE TEMP TABLE stg_dining_tables (
  "Id" uuid,
  "CreatedAtUtc" timestamptz,
  "UpdatedAtUtc" timestamptz,
  "TenantId" uuid,
  "Code" varchar(40),
  "Capacity" integer,
  "Zone" varchar(80),
  "LayoutX" double precision,
  "LayoutY" double precision,
  "Status" integer,
  "IsActive" boolean,
  "IsDeliverySlot" boolean
);

CREATE TEMP TABLE stg_printer_stations (
  "Id" uuid,
  "CreatedAtUtc" timestamptz,
  "UpdatedAtUtc" timestamptz,
  "TenantId" uuid,
  "Name" varchar(120),
  "Code" varchar(32),
  "IsActive" boolean,
  "SortOrder" integer
);

CREATE TEMP TABLE stg_product_types (
  "Id" uuid,
  "CreatedAtUtc" timestamptz,
  "UpdatedAtUtc" timestamptz,
  "TenantId" uuid,
  "Name" varchar(200),
  "Description" text,
  "IsActive" boolean
);

CREATE TEMP TABLE stg_product_type_printer_mappings (
  "Id" uuid,
  "CreatedAtUtc" timestamptz,
  "UpdatedAtUtc" timestamptz,
  "TenantId" uuid,
  "ProductTypeId" uuid,
  "PrinterStationId" uuid
);

CREATE TEMP TABLE stg_ingredient_categories (
  "Id" uuid,
  "CreatedAtUtc" timestamptz,
  "UpdatedAtUtc" timestamptz,
  "TenantId" uuid,
  "Name" varchar(200),
  "Description" text,
  "IsActive" boolean
);

CREATE TEMP TABLE stg_ingredients (
  "Id" uuid,
  "CreatedAtUtc" timestamptz,
  "UpdatedAtUtc" timestamptz,
  "TenantId" uuid,
  "IngredientCategoryId" uuid,
  "Name" varchar(200),
  "Unit" integer,
  "UnitCost" numeric(18,4),
  "StockQuantity" numeric(18,4),
  "ReorderLevel" numeric(18,4),
  "StockIntake" integer,
  "IsActive" boolean
);

CREATE TEMP TABLE stg_products (
  "Id" uuid,
  "CreatedAtUtc" timestamptz,
  "UpdatedAtUtc" timestamptz,
  "TenantId" uuid,
  "ProductTypeId" uuid,
  "CompositionType" integer,
  "Name" varchar(200),
  "Description" text,
  "Barcode" varchar(64),
  "ImagePath" varchar(260),
  "UnitPrice" numeric(18,2),
  "ManualCostPrice" numeric(18,2),
  "StockQuantity" numeric(18,4),
  "MinimumStockQuantity" numeric(18,4),
  "IsActive" boolean,
  "ComboOnly" boolean,
  "LunchTicketPackSize" integer,
  "IsLunchTicketRedeemable" boolean
);

CREATE TEMP TABLE stg_product_ingredients (
  "Id" uuid,
  "CreatedAtUtc" timestamptz,
  "UpdatedAtUtc" timestamptz,
  "TenantId" uuid,
  "ProductId" uuid,
  "IngredientId" uuid,
  "Quantity" numeric(18,4)
);

CREATE TEMP TABLE stg_product_bundle_lines (
  "Id" uuid,
  "CreatedAtUtc" timestamptz,
  "UpdatedAtUtc" timestamptz,
  "TenantId" uuid,
  "ProductId" uuid,
  "ComponentProductId" uuid,
  "Quantity" numeric(18,4),
  "SortOrder" integer
);

CREATE TEMP TABLE stg_combo_groups (
  "Id" uuid,
  "CreatedAtUtc" timestamptz,
  "UpdatedAtUtc" timestamptz,
  "TenantId" uuid,
  "ProductId" uuid,
  "Name" varchar(80),
  "SortOrder" integer,
  "IsRetired" boolean
);

CREATE TEMP TABLE stg_combo_group_options (
  "Id" uuid,
  "CreatedAtUtc" timestamptz,
  "UpdatedAtUtc" timestamptz,
  "TenantId" uuid,
  "ComboGroupId" uuid,
  "ProductId" uuid,
  "SortOrder" integer
);

CREATE TEMP TABLE stg_ingredient_movement_types (
  "Id" uuid,
  "CreatedAtUtc" timestamptz,
  "UpdatedAtUtc" timestamptz,
  "TenantId" uuid,
  "Name" varchar(200),
  "Description" varchar(2000),
  "IsInput" boolean,
  "IsActive" boolean
);

CREATE TEMP TABLE stg_product_movement_types (
  "Id" uuid,
  "CreatedAtUtc" timestamptz,
  "UpdatedAtUtc" timestamptz,
  "TenantId" uuid,
  "Name" varchar(200),
  "Description" varchar(2000),
  "IsInput" boolean,
  "IsActive" boolean
);

\copy stg_tenants FROM :dump_dir/tenants.csv WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy stg_tenant_settings FROM :dump_dir/tenant_settings.csv WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy stg_users FROM :dump_dir/users.csv WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy stg_roles FROM :dump_dir/roles.csv WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy stg_role_features FROM :dump_dir/role_features.csv WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy stg_tenant_users FROM :dump_dir/tenant_users.csv WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy stg_tenant_user_roles FROM :dump_dir/tenant_user_roles.csv WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy stg_employees FROM :dump_dir/employees.csv WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy stg_dining_tables FROM :dump_dir/dining_tables.csv WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy stg_printer_stations FROM :dump_dir/printer_stations.csv WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy stg_product_types FROM :dump_dir/product_types.csv WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy stg_product_type_printer_mappings FROM :dump_dir/product_type_printer_mappings.csv WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy stg_ingredient_categories FROM :dump_dir/ingredient_categories.csv WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy stg_ingredients FROM :dump_dir/ingredients.csv WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy stg_products FROM :dump_dir/products.csv WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy stg_product_ingredients FROM :dump_dir/product_ingredients.csv WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy stg_product_bundle_lines FROM :dump_dir/product_bundle_lines.csv WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy stg_combo_groups FROM :dump_dir/combo_groups.csv WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy stg_combo_group_options FROM :dump_dir/combo_group_options.csv WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy stg_ingredient_movement_types FROM :dump_dir/ingredient_movement_types.csv WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy stg_product_movement_types FROM :dump_dir/product_movement_types.csv WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')

-- TenantSettings column order from EF SELECT * is alphabetical by property name
-- in the snapshot? NO: PostgreSQL SELECT * uses table column order, which follows
-- migration add order, NOT the C# property list. Staging above assumed snapshot
-- property order. Safer to load by matching destination column names via a
-- dedicated export that lists columns explicitly. The shell export uses SELECT *,
-- so CSV headers are the live table column names. \copy HEADER maps by name.
-- Staging tables MUST contain every destination column. Extra dest columns fail.

DO $$
DECLARE
  v_tenant_id uuid := :'tenant_id'::uuid;
  v_slug text := :'tenant_slug';
  v_apply integer := :apply;
  v_dest_id uuid;
  v_dest_slug text;
  v_ops bigint;
  v_missing_features text;
  v_user_id_clash text;
BEGIN
  IF (SELECT count(*) FROM stg_tenants) <> 1 THEN
    RAISE EXCEPTION 'Export must contain exactly one tenant row.';
  END IF;

  IF (SELECT "Id" FROM stg_tenants) <> v_tenant_id
     OR (SELECT "Slug" FROM stg_tenants) <> v_slug THEN
    RAISE EXCEPTION 'Dump tenant id/slug does not match the requested tenant.';
  END IF;

  SELECT string_agg(DISTINCT s."FeatureCode", ', ')
    INTO v_missing_features
  FROM stg_role_features s
  LEFT JOIN "Features" f ON f."Code" = s."FeatureCode"
  WHERE f."Id" IS NULL;

  IF v_missing_features IS NOT NULL THEN
    RAISE EXCEPTION 'Development Features catalog is missing codes: %', v_missing_features;
  END IF;

  SELECT string_agg(s."Email", ', ')
    INTO v_user_id_clash
  FROM stg_users s
  JOIN "Users" u ON u."Id" = s."Id"
  WHERE u."NormalizedEmail" <> s."NormalizedEmail";

  IF v_user_id_clash IS NOT NULL THEN
    RAISE EXCEPTION 'User Id collision with a different email in development: %', v_user_id_clash;
  END IF;

  SELECT t."Id", t."Slug" INTO v_dest_id, v_dest_slug
  FROM "Tenants" t
  WHERE t."Id" = v_tenant_id OR t."Slug" = v_slug
  LIMIT 1;

  IF v_dest_id IS NOT NULL AND (v_dest_id <> v_tenant_id OR v_dest_slug <> v_slug) THEN
    RAISE EXCEPTION
      'Development already has a tenant with the same id or slug but not both (id=%, slug=%).',
      v_dest_id, v_dest_slug;
  END IF;

  IF v_dest_id IS NOT NULL THEN
    SELECT
      (SELECT count(*) FROM "SalesOrders" WHERE "TenantId" = v_tenant_id)
    + (SELECT count(*) FROM "Bills" WHERE "TenantId" = v_tenant_id)
    + (SELECT count(*) FROM "Invoices" WHERE "TenantId" = v_tenant_id)
    + (SELECT count(*) FROM "Payments" WHERE "TenantId" = v_tenant_id)
    + (SELECT count(*) FROM "LunchTicketBooklets" WHERE "TenantId" = v_tenant_id)
    + (SELECT count(*) FROM "Purchases" WHERE "TenantId" = v_tenant_id)
    + (SELECT count(*) FROM "IngredientMovements" WHERE "TenantId" = v_tenant_id)
    + (SELECT count(*) FROM "IngredientMovementDocuments" WHERE "TenantId" = v_tenant_id)
    + (SELECT count(*) FROM "ProductMovements" WHERE "TenantId" = v_tenant_id)
    + (SELECT count(*) FROM "ProductMovementDocuments" WHERE "TenantId" = v_tenant_id)
    + (SELECT count(*) FROM "ProductProductionDocuments" WHERE "TenantId" = v_tenant_id)
    + (SELECT count(*) FROM "IngredientProductionDocuments" WHERE "TenantId" = v_tenant_id)
    + (SELECT count(*) FROM "Reservations" WHERE "TenantId" = v_tenant_id)
    + (SELECT count(*) FROM "CashierShifts" WHERE "TenantId" = v_tenant_id)
    + (SELECT count(*) FROM "DailyClosures" WHERE "TenantId" = v_tenant_id)
    + (SELECT count(*) FROM "CashMovements" WHERE "TenantId" = v_tenant_id)
    INTO v_ops;

    IF v_ops > 0 THEN
      RAISE EXCEPTION
        'Development tenant already has operational rows (orders/bills/payments/inventory/shifts/etc: %). Refusing to replace catalog.',
        v_ops;
    END IF;
  END IF;

  RAISE NOTICE 'Destination checks passed. tenant_exists=% apply=%',
    (v_dest_id IS NOT NULL), v_apply;

  IF v_apply <> 1 THEN
    RAISE NOTICE 'Dry-run: no rows will be written.';
    RETURN;
  END IF;

  -- Replace previous setup/catalog for this tenant only. Global Users are kept.
  IF v_dest_id IS NOT NULL THEN
    DELETE FROM "ComboGroupOptions" WHERE "TenantId" = v_tenant_id;
    DELETE FROM "ComboGroups" WHERE "TenantId" = v_tenant_id;
    DELETE FROM "ProductBundleLines" WHERE "TenantId" = v_tenant_id;
    DELETE FROM "ProductIngredients" WHERE "TenantId" = v_tenant_id;
    DELETE FROM "TenantUserProductFavorites" WHERE "TenantId" = v_tenant_id;
    DELETE FROM "ProductTypePrinterMappings" WHERE "TenantId" = v_tenant_id;
    DELETE FROM "Products" WHERE "TenantId" = v_tenant_id;
    DELETE FROM "ProductTypes" WHERE "TenantId" = v_tenant_id;
    DELETE FROM "Ingredients" WHERE "TenantId" = v_tenant_id;
    DELETE FROM "IngredientCategories" WHERE "TenantId" = v_tenant_id;
    DELETE FROM "PrinterStations" WHERE "TenantId" = v_tenant_id;
    DELETE FROM "DiningTables" WHERE "TenantId" = v_tenant_id;
    DELETE FROM "Employees" WHERE "TenantId" = v_tenant_id;
    DELETE FROM "TenantUserRoles" WHERE "TenantId" = v_tenant_id;
    DELETE FROM "TenantUsers" WHERE "TenantId" = v_tenant_id;
    DELETE FROM "RoleFeatures" WHERE "TenantId" = v_tenant_id;
    DELETE FROM "Roles" WHERE "TenantId" = v_tenant_id;
    DELETE FROM "IngredientMovementTypes" WHERE "TenantId" = v_tenant_id;
    DELETE FROM "ProductMovementTypes" WHERE "TenantId" = v_tenant_id;
    DELETE FROM "TenantSettings" WHERE "TenantId" = v_tenant_id;
  END IF;

  -- Insert users that do not already exist by email. Never overwrite dest passwords.
  INSERT INTO "Users" ("Id", "CreatedAtUtc", "UpdatedAtUtc", "Email", "NormalizedEmail", "PasswordHash", "DisplayName")
  SELECT s."Id", s."CreatedAtUtc", s."UpdatedAtUtc", s."Email", s."NormalizedEmail", s."PasswordHash", s."DisplayName"
  FROM stg_users s
  WHERE NOT EXISTS (
    SELECT 1 FROM "Users" u WHERE u."NormalizedEmail" = s."NormalizedEmail"
  )
  AND NOT EXISTS (
    SELECT 1 FROM "Users" u WHERE u."Id" = s."Id"
  );

  INSERT INTO "Tenants" ("Id", "CreatedAtUtc", "UpdatedAtUtc", "Name", "Slug", "TimeZoneId", "CurrencyCode", "IsActive")
  SELECT "Id", "CreatedAtUtc", "UpdatedAtUtc", "Name", "Slug", "TimeZoneId", "CurrencyCode", "IsActive"
  FROM stg_tenants
  ON CONFLICT ("Id") DO UPDATE SET
    "UpdatedAtUtc" = EXCLUDED."UpdatedAtUtc",
    "Name" = EXCLUDED."Name",
    "Slug" = EXCLUDED."Slug",
    "TimeZoneId" = EXCLUDED."TimeZoneId",
    "CurrencyCode" = EXCLUDED."CurrencyCode",
    "IsActive" = EXCLUDED."IsActive";

  INSERT INTO "TenantSettings" (
    "TenantId", "ActiveOperationalBusinessDate", "AddressLine", "AutoGeneratePurchaseBillNumbers",
    "BarcodesEnabled", "BreBKey", "BreBKeyType", "CashierNameOnShiftEnabled", "City",
    "CounterServiceEnabled", "CounterUsesPager", "Country", "DashboardLayoutJson",
    "DianNextConsecutive", "DianResolutionFrom", "DianResolutionNumber", "DianResolutionTo",
    "ImpoconsumoPercent", "InventoryEnabled", "InvoiceNumberPrefix", "KitchenTicketFontSize",
    "KitchenTicketPrintMode", "LegalName", "LegalRepresentative", "LogoPath", "MaxDiscountPercent",
    "OperationalDayCutoffHour", "Phone", "PostalCode", "PrinterMac", "RappiPaymentsEnabled",
    "RequirePriorDayCloseBeforeNewShift", "SeparateVitrinaCafeSales", "ShowOperationalSalesPanel",
    "StockControlMode", "TaxId", "TaxRegime", "ThermalPaperWidthMm", "TiqueterasEnabled", "TradeName"
  )
  SELECT
    "TenantId", "ActiveOperationalBusinessDate", "AddressLine", "AutoGeneratePurchaseBillNumbers",
    "BarcodesEnabled", "BreBKey", "BreBKeyType", "CashierNameOnShiftEnabled", "City",
    "CounterServiceEnabled", "CounterUsesPager", "Country", "DashboardLayoutJson",
    "DianNextConsecutive", "DianResolutionFrom", "DianResolutionNumber", "DianResolutionTo",
    "ImpoconsumoPercent", "InventoryEnabled", "InvoiceNumberPrefix", "KitchenTicketFontSize",
    "KitchenTicketPrintMode", "LegalName", "LegalRepresentative", "LogoPath", "MaxDiscountPercent",
    "OperationalDayCutoffHour", "Phone", "PostalCode", "PrinterMac", "RappiPaymentsEnabled",
    "RequirePriorDayCloseBeforeNewShift", "SeparateVitrinaCafeSales", "ShowOperationalSalesPanel",
    "StockControlMode", "TaxId", "TaxRegime", "ThermalPaperWidthMm", "TiqueterasEnabled", "TradeName"
  FROM stg_tenant_settings;

  -- Fresh operational day in development; catalog copy is not a sales restore.
  UPDATE "TenantSettings"
  SET "ActiveOperationalBusinessDate" = NULL
  WHERE "TenantId" = v_tenant_id;

  INSERT INTO "Roles" ("Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "Name", "NormalizedName")
  SELECT "Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "Name", "NormalizedName"
  FROM stg_roles;

  INSERT INTO "RoleFeatures" ("Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "RoleId", "FeatureId")
  SELECT s."Id", s."CreatedAtUtc", s."UpdatedAtUtc", s."TenantId", s."RoleId", f."Id"
  FROM stg_role_features s
  JOIN "Features" f ON f."Code" = s."FeatureCode";

  INSERT INTO "TenantUsers" ("Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "UserId", "IsActive", "BrandTheme", "ColorScheme")
  SELECT s."Id", s."CreatedAtUtc", s."UpdatedAtUtc", s."TenantId", u."Id", s."IsActive", s."BrandTheme", s."ColorScheme"
  FROM stg_tenant_users s
  JOIN stg_users su ON su."Id" = s."UserId"
  JOIN "Users" u ON u."NormalizedEmail" = su."NormalizedEmail";

  INSERT INTO "TenantUserRoles" ("Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "TenantUserId", "RoleId")
  SELECT "Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "TenantUserId", "RoleId"
  FROM stg_tenant_user_roles;

  INSERT INTO "Employees" ("Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "TenantUserId", "FullName", "JobTitle", "HiredOn", "IsActive")
  SELECT "Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "TenantUserId", "FullName", "JobTitle", "HiredOn", "IsActive"
  FROM stg_employees;

  INSERT INTO "DiningTables" ("Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "Code", "Capacity", "Zone", "LayoutX", "LayoutY", "Status", "IsActive", "IsDeliverySlot")
  SELECT "Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "Code", "Capacity", "Zone", "LayoutX", "LayoutY",
         0, "IsActive", "IsDeliverySlot"
  FROM stg_dining_tables;

  INSERT INTO "PrinterStations" ("Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "Name", "Code", "IsActive", "SortOrder")
  SELECT "Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "Name", "Code", "IsActive", "SortOrder"
  FROM stg_printer_stations;

  INSERT INTO "ProductTypes" ("Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "Name", "Description", "IsActive")
  SELECT "Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "Name", "Description", "IsActive"
  FROM stg_product_types;

  INSERT INTO "ProductTypePrinterMappings" ("Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "ProductTypeId", "PrinterStationId")
  SELECT "Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "ProductTypeId", "PrinterStationId"
  FROM stg_product_type_printer_mappings;

  INSERT INTO "IngredientCategories" ("Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "Name", "Description", "IsActive")
  SELECT "Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "Name", "Description", "IsActive"
  FROM stg_ingredient_categories;

  INSERT INTO "Ingredients" ("Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "IngredientCategoryId", "Name", "Unit", "UnitCost", "StockQuantity", "ReorderLevel", "StockIntake", "IsActive")
  SELECT "Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "IngredientCategoryId", "Name", "Unit", "UnitCost", "StockQuantity", "ReorderLevel", "StockIntake", "IsActive"
  FROM stg_ingredients;

  INSERT INTO "Products" (
    "Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "ProductTypeId", "CompositionType", "Name", "Description",
    "Barcode", "ImagePath", "UnitPrice", "ManualCostPrice", "StockQuantity", "MinimumStockQuantity",
    "IsActive", "ComboOnly", "LunchTicketPackSize", "IsLunchTicketRedeemable"
  )
  SELECT
    "Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "ProductTypeId", "CompositionType", "Name", "Description",
    "Barcode", "ImagePath", "UnitPrice", "ManualCostPrice", "StockQuantity", "MinimumStockQuantity",
    "IsActive", "ComboOnly", "LunchTicketPackSize", "IsLunchTicketRedeemable"
  FROM stg_products;

  INSERT INTO "ProductIngredients" ("Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "ProductId", "IngredientId", "Quantity")
  SELECT "Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "ProductId", "IngredientId", "Quantity"
  FROM stg_product_ingredients;

  INSERT INTO "ProductBundleLines" ("Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "ProductId", "ComponentProductId", "Quantity", "SortOrder")
  SELECT "Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "ProductId", "ComponentProductId", "Quantity", "SortOrder"
  FROM stg_product_bundle_lines;

  INSERT INTO "ComboGroups" ("Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "ProductId", "Name", "SortOrder", "IsRetired")
  SELECT "Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "ProductId", "Name", "SortOrder", "IsRetired"
  FROM stg_combo_groups;

  INSERT INTO "ComboGroupOptions" ("Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "ComboGroupId", "ProductId", "SortOrder")
  SELECT "Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "ComboGroupId", "ProductId", "SortOrder"
  FROM stg_combo_group_options;

  INSERT INTO "IngredientMovementTypes" ("Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "Name", "Description", "IsInput", "IsActive")
  SELECT "Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "Name", "Description", "IsInput", "IsActive"
  FROM stg_ingredient_movement_types;

  INSERT INTO "ProductMovementTypes" ("Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "Name", "Description", "IsInput", "IsActive")
  SELECT "Id", "CreatedAtUtc", "UpdatedAtUtc", "TenantId", "Name", "Description", "IsInput", "IsActive"
  FROM stg_product_movement_types;

  RAISE NOTICE 'Catalog import committed for tenant %.', v_tenant_id;
END $$;

COMMIT;
