ALTER TABLE compras.pedidos ADD COLUMN aprovacao char(1) NOT NULL DEFAULT 'L' CHECK(aprovacao IN ('L','R','P','A','N'));
ALTER TABLE compras.pedidos ALTER COLUMN aprovacao SET DEFAULT 'R';
CREATE TABLE compras.pedido_aprovacoes (
 empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,pedido_id uuid NOT NULL,versao bigint NOT NULL,
 usuario_id uuid NOT NULL REFERENCES infra.usuarios(id),instante_utc timestamptz NOT NULL DEFAULT clock_timestamp(),
 assinatura char(64) NOT NULL CHECK(assinatura ~ '^[0-9a-f]{64}$'),documento jsonb NOT NULL,
 PRIMARY KEY(empresa_id,pedido_id),
 FOREIGN KEY(empresa_id,estabelecimento_id,pedido_id) REFERENCES compras.pedidos(empresa_id,estabelecimento_id,id)
);
CREATE TABLE compras.pedido_copias (
 empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,pedido_id uuid NOT NULL,origem_id uuid NOT NULL,origem_versao bigint NOT NULL,
 CHECK(pedido_id<>origem_id),PRIMARY KEY(empresa_id,pedido_id),
 FOREIGN KEY(empresa_id,estabelecimento_id,pedido_id) REFERENCES compras.pedidos(empresa_id,estabelecimento_id,id),
 FOREIGN KEY(empresa_id,estabelecimento_id,origem_id) REFERENCES compras.pedidos(empresa_id,estabelecimento_id,id)
);
CREATE TABLE compras.pedido_eventos (
 empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,pedido_id uuid NOT NULL,versao bigint NOT NULL,
 usuario_id uuid NOT NULL REFERENCES infra.usuarios(id),instante_utc timestamptz NOT NULL DEFAULT clock_timestamp(),
 evento varchar(40) NOT NULL,motivo varchar(300),PRIMARY KEY(empresa_id,pedido_id,versao),
 FOREIGN KEY(empresa_id,estabelecimento_id,pedido_id) REFERENCES compras.pedidos(empresa_id,estabelecimento_id,id)
);
REVOKE UPDATE,DELETE,TRUNCATE ON compras.pedido_aprovacoes,compras.pedido_copias,compras.pedido_eventos FROM ofir_app;
CREATE FUNCTION compras.proteger_pedido_aprovado() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
 IF TG_OP='INSERT' THEN
  IF NEW.aprovacao='L' THEN RAISE EXCEPTION 'Novos pedidos exigem aprovação própria' USING ERRCODE='23514';END IF;
 ELSE
  IF OLD.aprovacao='A' AND (NEW.aprovacao<>'A' OR ROW(NEW.referencia,NEW.fornecedor_id,NEW.prevista,NEW.empresa_id,NEW.estabelecimento_id,NEW.numero,NEW.id)
      IS DISTINCT FROM ROW(OLD.referencia,OLD.fornecedor_id,OLD.prevista,OLD.empresa_id,OLD.estabelecimento_id,OLD.numero,OLD.id)) THEN
   RAISE EXCEPTION 'Conteúdo de pedido aprovado é imutável' USING ERRCODE='23514';
  END IF;
  IF NEW.aprovacao='L' AND OLD.aprovacao<>'L' THEN RAISE EXCEPTION 'Pedido novo não pode ser legado' USING ERRCODE='23514';END IF;
 END IF;
 RETURN NEW;
END;$$;
CREATE TRIGGER proteger_pedido_aprovado BEFORE INSERT OR UPDATE ON compras.pedidos FOR EACH ROW EXECUTE FUNCTION compras.proteger_pedido_aprovado();
CREATE FUNCTION compras.proteger_itens_aprovados() RETURNS trigger LANGUAGE plpgsql AS $$
DECLARE target_company uuid;target_order uuid;
BEGIN
 IF TG_OP='DELETE' THEN target_company:=OLD.empresa_id;target_order:=OLD.pedido_id;ELSE target_company:=NEW.empresa_id;target_order:=NEW.pedido_id;END IF;
 PERFORM 1 FROM compras.pedidos WHERE empresa_id=target_company AND id=target_order FOR UPDATE;
 IF EXISTS(SELECT 1 FROM compras.pedidos WHERE empresa_id=target_company AND id=target_order AND aprovacao='A') THEN
  RAISE EXCEPTION 'Itens de pedido aprovado são imutáveis' USING ERRCODE='23514';
 END IF;
 IF TG_OP='UPDATE' AND (OLD.empresa_id,OLD.pedido_id) IS DISTINCT FROM (NEW.empresa_id,NEW.pedido_id) THEN
  RAISE EXCEPTION 'Não mover linhas entre pedidos' USING ERRCODE='23514';
 END IF;
 IF TG_OP='DELETE' THEN RETURN OLD;ELSE RETURN NEW;END IF;
END;$$;
CREATE TRIGGER proteger_itens_aprovados BEFORE INSERT OR UPDATE OR DELETE ON compras.pedido_itens FOR EACH ROW EXECUTE FUNCTION compras.proteger_itens_aprovados();
