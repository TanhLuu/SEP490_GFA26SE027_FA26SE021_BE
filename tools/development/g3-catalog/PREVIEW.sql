START TRANSACTION;

CREATE TABLE public."CompanyCatalogItem" (
    "CatalogItemId" uuid NOT NULL,
    "CompanyId" uuid NOT NULL,
    "Kind" character varying(20) NOT NULL,
    "Name" character varying(160) NOT NULL,
    "Description" character varying(4000),
    "Price" numeric(18,2),
    "UnitId" uuid,
    "Status" character varying(20) NOT NULL,
    "Version" bigint NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_CompanyCatalogItem" PRIMARY KEY ("CatalogItemId"),
    CONSTRAINT "CK_CompanyCatalogItem_Kind" CHECK ("Kind" IN ('PRODUCT','SERVICE')),
    CONSTRAINT "CK_CompanyCatalogItem_Name" CHECK (length(trim("Name")) > 0),
    CONSTRAINT "CK_CompanyCatalogItem_Price" CHECK ("Price" IS NULL OR "Price" >= 0),
    CONSTRAINT "CK_CompanyCatalogItem_Status" CHECK ("Status" IN ('ACTIVE','HIDDEN')),
    CONSTRAINT "CK_CompanyCatalogItem_Version" CHECK ("Version" > 0),
    CONSTRAINT "FK_CompanyCatalogItem_MeasurementUnit_UnitId" FOREIGN KEY ("UnitId") REFERENCES "MeasurementUnit" ("MeasurementUnitId") ON DELETE RESTRICT
);

CREATE INDEX "IX_CompanyCatalogItem_CompanyId_Status" ON public."CompanyCatalogItem" ("CompanyId", "Status");

CREATE INDEX "IX_CompanyCatalogItem_UnitId" ON public."CompanyCatalogItem" ("UnitId");

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261022041330_AddCompanyCatalog', '8.0.11');

COMMIT;

