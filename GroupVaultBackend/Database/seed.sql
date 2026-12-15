INSERT INTO tenants (tenant_name, tenant_code) 
VALUES ('Sharma & Associates', 'SHARMA_CA');

INSERT INTO users (tenant_id, full_name, username, password_hash, role) 
VALUES 
    (1, 'Mrityunjay Admin', 'admin1', 'admin123', 'ADMIN'),
    (1, 'Client User', 'client1', 'client123', 'USER');


UPDATE users 
SET password_hash = encode(sha256(password_hash::bytea), 'hex')
WHERE username IN ('admin1', 'client1');