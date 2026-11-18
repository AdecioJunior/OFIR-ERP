-- A empresa é provisionada uma vez; a aplicação configura a existente e inclui apenas filiais.
REVOKE INSERT,DELETE,TRUNCATE ON infra.empresas FROM ofir_app;
