
-- ============================================
-- GROUPVAULT DATABASE
-- PostgreSQL
-- Corrected and Improved Version
-- ============================================


-- 1. TENANTS
-- Organizations / CA Firms / Client Companies

CREATE TABLE tenants (
    tenant_id SERIAL PRIMARY KEY,

    tenant_name VARCHAR(150) NOT NULL,

    tenant_code VARCHAR(30) UNIQUE NOT NULL,

    is_active BOOLEAN NOT NULL DEFAULT TRUE,

    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);


-- 2. USERS
-- Admins and Regular Users belonging to a Tenant

CREATE TABLE users (
    user_id SERIAL PRIMARY KEY,

    tenant_id INT NOT NULL,

    full_name VARCHAR(120) NOT NULL,

    username VARCHAR(60) NOT NULL,

    password_hash TEXT NOT NULL,

    role VARCHAR(20) NOT NULL
        CHECK (role IN ('ADMIN', 'USER')),

    is_active BOOLEAN NOT NULL DEFAULT TRUE,

    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,

    FOREIGN KEY (tenant_id)
        REFERENCES tenants(tenant_id)
        ON DELETE CASCADE,

    UNIQUE (tenant_id, username),

    -- Required for tenant-safe composite foreign keys
    UNIQUE (tenant_id, user_id)
);


-- 3. FILES
-- Documents uploaded by Admin and assigned to a User

CREATE TABLE files (
    file_id SERIAL PRIMARY KEY,

    tenant_id INT NOT NULL,

    file_name VARCHAR(255) NOT NULL,

    stored_file_path TEXT NOT NULL,

    file_size_bytes BIGINT NOT NULL
        CHECK (file_size_bytes >= 0),

    mime_type VARCHAR(150),

    file_hash VARCHAR(128),

    uploaded_by INT NOT NULL,

    assigned_to INT NOT NULL,

    is_deleted BOOLEAN NOT NULL DEFAULT FALSE,

    uploaded_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,

    FOREIGN KEY (tenant_id)
        REFERENCES tenants(tenant_id)
        ON DELETE CASCADE,

    -- Uploader must belong to the same tenant
    FOREIGN KEY (tenant_id, uploaded_by)
        REFERENCES users(tenant_id, user_id),

    -- Assigned user must belong to the same tenant
    FOREIGN KEY (tenant_id, assigned_to)
        REFERENCES users(tenant_id, user_id),

    -- Required for tenant-safe audit log relationship
    UNIQUE (tenant_id, file_id)
);


-- 4. AUDIT LOGS
-- Records important activities performed in the software

CREATE TABLE audit_logs (
    log_id BIGSERIAL PRIMARY KEY,

    tenant_id INT NOT NULL,

    user_id INT,

    file_id INT,

    action_type VARCHAR(40) NOT NULL
        CHECK (
            action_type IN (
                'LOGIN_SUCCESS',
                'LOGIN_FAILED',
                'USER_CREATED',
                'USER_UPDATED',
                'USER_DEACTIVATED',
                'FILE_UPLOADED',
                'FILE_DOWNLOADED',
                'FILE_DELETED',
                'FILE_ACCESS_DENIED',
                'PASSWORD_CHANGED'
            )
        ),

    details TEXT,

    action_timestamp TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,

    FOREIGN KEY (tenant_id)
        REFERENCES tenants(tenant_id),

    -- User must belong to the same tenant
    FOREIGN KEY (tenant_id, user_id)
        REFERENCES users(tenant_id, user_id),

    -- File must belong to the same tenant
    FOREIGN KEY (tenant_id, file_id)
        REFERENCES files(tenant_id, file_id)
);


-- ============================================
-- 5. PERFORMANCE INDEXES
-- ============================================


-- Find documents assigned to a particular user
-- Excludes soft-deleted documents

CREATE INDEX idx_files_tenant_assigned
ON files(tenant_id, assigned_to)
WHERE is_deleted = FALSE;


-- Find documents uploaded by a particular user

CREATE INDEX idx_files_uploaded_by
ON files(tenant_id, uploaded_by);


-- Retrieve audit history of a tenant

CREATE INDEX idx_audit_logs_tenant_time
ON audit_logs(tenant_id, action_timestamp DESC);


-- Find a user's activity history

CREATE INDEX idx_audit_logs_user
ON audit_logs(tenant_id, user_id);


-- ============================================
-- END OF DATABASE STRUCTURE
-- ============================================
