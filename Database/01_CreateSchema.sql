-- ============================================================
-- FastFoodPOS — SQL Server Database Schema
-- Migrated from SQLite (database/database.sql)
-- ============================================================

IF DB_ID(N'FastFoodPOS') IS NULL
BEGIN
    CREATE DATABASE FastFoodPOS;
END
GO

USE FastFoodPOS;
GO

-- ------------------------------------------------------------
-- Categories
-- ------------------------------------------------------------
IF OBJECT_ID(N'dbo.categories', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.categories (
        id      INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        name    NVARCHAR(100) NOT NULL,
        image   NVARCHAR(500) NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_categories_name' AND object_id = OBJECT_ID(N'dbo.categories'))
    CREATE INDEX idx_categories_name ON dbo.categories(name);
GO

-- ------------------------------------------------------------
-- Products
-- ------------------------------------------------------------
IF OBJECT_ID(N'dbo.products', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.products (
        id           INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        category_id  INT NOT NULL,
        name         NVARCHAR(150) NOT NULL,
        description  NVARCHAR(MAX) NULL,
        large_image  NVARCHAR(500) NULL,
        small_image  NVARCHAR(500) NULL,
        price        DECIMAL(10,2) NOT NULL CONSTRAINT DF_products_price DEFAULT (0),
        CONSTRAINT fk_products_category FOREIGN KEY (category_id)
            REFERENCES dbo.categories(id) ON DELETE NO ACTION ON UPDATE CASCADE,
        CONSTRAINT chk_products_price CHECK (price >= 0)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_products_category_id' AND object_id = OBJECT_ID(N'dbo.products'))
    CREATE INDEX idx_products_category_id ON dbo.products(category_id);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_products_name' AND object_id = OBJECT_ID(N'dbo.products'))
    CREATE INDEX idx_products_name ON dbo.products(name);
GO

-- ------------------------------------------------------------
-- Orders
-- ------------------------------------------------------------
IF OBJECT_ID(N'dbo.orders', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.orders (
        id             INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        order_number   NVARCHAR(30) NOT NULL,
        subtotal       DECIMAL(10,2) NOT NULL CONSTRAINT DF_orders_subtotal DEFAULT (0),
        gst_amount     DECIMAL(10,2) NOT NULL CONSTRAINT DF_orders_gst DEFAULT (0),
        total_amount   DECIMAL(10,2) NOT NULL CONSTRAINT DF_orders_total DEFAULT (0),
        status         NVARCHAR(30) NOT NULL CONSTRAINT DF_orders_status DEFAULT (N'pending'),
        payment_method NVARCHAR(30) NULL,
        order_type     NVARCHAR(30) NULL,
        customer_name  NVARCHAR(150) NULL,
        customer_email NVARCHAR(255) NULL,
        created_date   DATETIME2 NOT NULL CONSTRAINT DF_orders_created DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT uq_orders_order_number UNIQUE (order_number),
        CONSTRAINT chk_orders_subtotal CHECK (subtotal >= 0),
        CONSTRAINT chk_orders_gst CHECK (gst_amount >= 0),
        CONSTRAINT chk_orders_total CHECK (total_amount >= 0),
        CONSTRAINT chk_orders_status CHECK (status IN (N'pending', N'confirmed', N'preparing', N'ready', N'completed', N'cancelled'))
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_orders_status' AND object_id = OBJECT_ID(N'dbo.orders'))
    CREATE INDEX idx_orders_status ON dbo.orders(status);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_orders_created_date' AND object_id = OBJECT_ID(N'dbo.orders'))
    CREATE INDEX idx_orders_created_date ON dbo.orders(created_date);
GO

-- ------------------------------------------------------------
-- Order Items
-- ------------------------------------------------------------
IF OBJECT_ID(N'dbo.order_items', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.order_items (
        id         INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        order_id   INT NOT NULL,
        product_id INT NOT NULL,
        quantity   INT NOT NULL CONSTRAINT DF_order_items_qty DEFAULT (1),
        price      DECIMAL(10,2) NOT NULL,
        CONSTRAINT fk_order_items_order FOREIGN KEY (order_id)
            REFERENCES dbo.orders(id) ON DELETE CASCADE ON UPDATE CASCADE,
        CONSTRAINT fk_order_items_product FOREIGN KEY (product_id)
            REFERENCES dbo.products(id) ON DELETE NO ACTION ON UPDATE CASCADE,
        CONSTRAINT chk_order_items_quantity CHECK (quantity > 0),
        CONSTRAINT chk_order_items_price CHECK (price >= 0)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_order_items_order_id' AND object_id = OBJECT_ID(N'dbo.order_items'))
    CREATE INDEX idx_order_items_order_id ON dbo.order_items(order_id);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_order_items_product_id' AND object_id = OBJECT_ID(N'dbo.order_items'))
    CREATE INDEX idx_order_items_product_id ON dbo.order_items(product_id);
GO

-- ------------------------------------------------------------
-- Users (staff / admin)
-- ------------------------------------------------------------
IF OBJECT_ID(N'dbo.users', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.users (
        id       INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        name     NVARCHAR(100) NOT NULL,
        email    NVARCHAR(255) NOT NULL,
        password NVARCHAR(255) NOT NULL,
        role     NVARCHAR(30) NOT NULL CONSTRAINT DF_users_role DEFAULT (N'cashier'),
        CONSTRAINT uq_users_email UNIQUE (email),
        CONSTRAINT chk_users_role CHECK (role IN (N'admin', N'manager', N'cashier', N'kitchen'))
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_users_role' AND object_id = OBJECT_ID(N'dbo.users'))
    CREATE INDEX idx_users_role ON dbo.users(role);
GO

PRINT 'FastFoodPOS schema created successfully.';
GO
