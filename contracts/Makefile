.PHONY: all clean python rust go typescript csharp install-tools

# Versión de los contratos
VERSION := v1

# Directorios de salida
OUT_DIR := gen
PYTHON_OUT := $(OUT_DIR)/python
RUST_OUT := $(OUT_DIR)/rust
GO_OUT := $(OUT_DIR)/go
TS_OUT := $(OUT_DIR)/typescript
CSHARP_OUT := $(OUT_DIR)/csharp

# Archivos protobuf
PROTO_FILES := $(wildcard proto/*.proto)

all: python rust go typescript csharp

# Instalar herramientas necesarias
install-tools:
	@echo "Installing protobuf compiler tools..."
	pip install grpcio-tools mypy-protobuf
	cargo install protobuf-codegen
	go install google.golang.org/protobuf/cmd/protoc-gen-go@latest
	go install google.golang.org/grpc/cmd/protoc-gen-go-grpc@latest
	npm install -g protoc-gen-ts

# Generar Python
python:
	@echo "Generating Python bindings..."
	@mkdir -p $(PYTHON_OUT)
	python3 -m grpc_tools.protoc \
		-I proto \
		--python_out=$(PYTHON_OUT) \
		--mypy_out=$(PYTHON_OUT) \
		$(PROTO_FILES)
	@echo "# Generated Python bindings $(VERSION)" > $(PYTHON_OUT)/__init__.py
	@echo "✓ Python bindings generated in $(PYTHON_OUT)"

# Generar Rust
rust:
	@echo "Generating Rust bindings..."
	@mkdir -p $(RUST_OUT)
	protoc \
		-I proto \
		-I ~/.local/lib/python3.12/site-packages/grpc_tools/_proto \
		--rs_out=$(RUST_OUT) \
		$(PROTO_FILES)
	@echo "✓ Rust bindings generated in $(RUST_OUT)"

# Generar Go
go:
	@echo "Generating Go bindings..."
	@mkdir -p $(GO_OUT)
	protoc \
		-I proto \
		-I /usr/include \
		--go_out=$(GO_OUT) \
		--go_opt=paths=source_relative \
		$(PROTO_FILES)
	@echo "✓ Go bindings generated in $(GO_OUT)"

# Generar TypeScript
typescript:
	@echo "Generating TypeScript bindings..."
	@mkdir -p $(TS_OUT)
	protoc \
		-I proto \
		--ts_out=$(TS_OUT) \
		$(PROTO_FILES)
	@echo "✓ TypeScript bindings generated in $(TS_OUT)"

# Generar C# (para Unity)
csharp:
	@echo "Generating C# bindings..."
	@mkdir -p $(CSHARP_OUT)
	protoc \
		-I proto \
		-I /usr/include \
		--csharp_out=$(CSHARP_OUT) \
		$(PROTO_FILES)
	@echo "✓ C# bindings generated in $(CSHARP_OUT)"

# Limpiar archivos generados
clean:
	@echo "Cleaning generated files..."
	rm -rf $(OUT_DIR)
	@echo "✓ Cleaned"

# Validar schemas
validate:
	@echo "Validating protobuf schemas..."
	protoc \
		-I proto \
		--descriptor_set_out=/dev/null \
		$(PROTO_FILES)
	@echo "✓ All schemas valid"

# Empaquetar para distribución
package: all
	@echo "Packaging contracts $(VERSION)..."
	@mkdir -p dist/$(VERSION)
	cp -r $(OUT_DIR)/* dist/$(VERSION)/
	tar -czf sentinel-contracts-$(VERSION).tar.gz -C dist $(VERSION)
	@echo "✓ Package created: sentinel-contracts-$(VERSION).tar.gz"
