-- Runtime can inspect compatibility, but cannot write or remove the DbUp journal.
GRANT SELECT ON public.schemaversions TO ofir_app;
